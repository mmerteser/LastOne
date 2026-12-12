using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Domain;

namespace LastOne.Application.Intake;

/// <summary>
/// How Merkez handles a marketplace's order message. The work is split into three explicit steps so the
/// simulation can put time between them, while <see cref="HandleAsync"/> runs them back to back for the real
/// service:
/// <list type="number">
/// <item><see cref="PrepareAsync"/>: check the inbox, load the stock, decide (in memory).</item>
/// <item><see cref="CommitAsync"/>: one transaction for stock, outbox and inbox rows.</item>
/// <item><see cref="PublishDirectAsync"/>: without an outbox, publish right after the commit. This second write
/// is the dual-write problem: the commit has happened, the publish may not.</item>
/// </list>
/// </summary>
public sealed class OrderIntakeHandler(
    IMerkezStore store,
    IEventPublisher publisher,
    LayerSet layers,
    Func<Guid> newEventId)
{
    public LayerSet Layers => layers;

    public async ValueTask<IntakeAttempt> PrepareAsync(OrderMessage message, CancellationToken cancellationToken)
    {
        if (layers.Inbox && await store.WasProcessedAsync(message.MessageId, cancellationToken))
        {
            return IntakeAttempt.Duplicate(message);
        }

        var stock = await store.LoadStockAsync(cancellationToken);
        var stockEvent = message.Intent == OrderIntent.Reserve
            ? stock.Reserve(message.Order)
            : stock.BookSale(message.Order);

        List<MerkezEvent> events = [MerkezEvent.Verdict(newEventId(), stockEvent)];
        if (layers.StockEvents && stockEvent.ChangedStock)
        {
            events.Add(MerkezEvent.StockChanged(newEventId(), stockEvent.Available, stockEvent.Version));
        }

        return IntakeAttempt.Decided(message, stock, stockEvent, events);
    }

    public async ValueTask<CommitOutcome> CommitAsync(IntakeAttempt attempt, CancellationToken cancellationToken)
    {
        if (attempt.IsDuplicate)
        {
            return CommitOutcome.Duplicate;
        }

        var commit = new IntakeCommit(
            attempt.Stock!,
            OutboxEvents: layers.Outbox ? attempt.Events : [],
            InboxMessageId: layers.Inbox ? attempt.Message.MessageId : null);
        try
        {
            await store.CommitAsync(commit, cancellationToken);
            return CommitOutcome.Committed;
        }
        catch (ConcurrencyConflictException)
        {
            return CommitOutcome.Conflict;
        }
        catch (DuplicateMessageException)
        {
            // Two copies were in flight together; the other one committed first.
            return CommitOutcome.Duplicate;
        }
    }

    /// <summary>Publishes the decided events when there is no outbox. Returns the events that were lost.</summary>
    public async ValueTask<IReadOnlyList<MerkezEvent>> PublishDirectAsync(
        IntakeAttempt attempt,
        CancellationToken cancellationToken)
    {
        if (layers.Outbox || attempt.IsDuplicate)
        {
            return [];
        }

        List<MerkezEvent> lost = [];
        foreach (var message in attempt.Events)
        {
            try
            {
                await publisher.PublishAsync(message, cancellationToken);
            }
            catch (TransportUnavailableException)
            {
                // The stock change is already committed and cannot be taken back; the typical code logs and
                // moves on. The marketplace never hears about it.
                lost.Add(message);
            }
        }

        return lost;
    }

    /// <summary>All three steps for the real service, retrying on optimistic concurrency conflicts.</summary>
    public async Task<IntakeResult> HandleAsync(
        OrderMessage message,
        int maxAttempts,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        var conflicts = 0;
        for (var i = 0; i < maxAttempts; i++)
        {
            var attempt = await PrepareAsync(message, cancellationToken);
            switch (await CommitAsync(attempt, cancellationToken))
            {
                case CommitOutcome.Duplicate:
                    return new IntakeResult(IntakeStatus.Duplicate, null, conflicts, []);
                case CommitOutcome.Conflict:
                    conflicts++;
                    continue;
                case CommitOutcome.Committed:
                    var lost = await PublishDirectAsync(attempt, cancellationToken);
                    return new IntakeResult(IntakeStatus.Committed, attempt.StockEvent, conflicts, lost);
            }
        }

        return new IntakeResult(IntakeStatus.GaveUp, null, conflicts, []);
    }
}

public enum CommitOutcome
{
    Committed,
    Conflict,
    Duplicate,
}

public enum IntakeStatus
{
    Committed,
    Duplicate,
    GaveUp,
}

public sealed record IntakeResult(
    IntakeStatus Status,
    StockEvent? StockEvent,
    int Conflicts,
    IReadOnlyList<MerkezEvent> LostEvents);

/// <summary>The result of <see cref="OrderIntakeHandler.PrepareAsync"/>: a decision not yet written.</summary>
public sealed class IntakeAttempt
{
    private IntakeAttempt(
        OrderMessage message,
        StockItem? stock,
        StockEvent? stockEvent,
        IReadOnlyList<MerkezEvent> events)
    {
        Message = message;
        Stock = stock;
        StockEvent = stockEvent;
        Events = events;
    }

    public OrderMessage Message { get; }

    public StockItem? Stock { get; }

    public StockEvent? StockEvent { get; }

    public IReadOnlyList<MerkezEvent> Events { get; }

    public bool IsDuplicate => Stock is null;

    internal static IntakeAttempt Duplicate(OrderMessage message) => new(message, null, null, []);

    internal static IntakeAttempt Decided(
        OrderMessage message,
        StockItem stock,
        StockEvent stockEvent,
        IReadOnlyList<MerkezEvent> events) => new(message, stock, stockEvent, events);
}
