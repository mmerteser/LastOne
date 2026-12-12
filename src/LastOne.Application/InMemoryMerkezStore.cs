using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Domain;

namespace LastOne.Application;

/// <summary>
/// Merkez's database held in memory, with the same rules as the SQL store: the stock row is guarded by its
/// version, the inbox by its primary key, and a commit is all or nothing. Used by the simulation and the
/// single-process demo. Not thread-safe by design: callers serialize access (the simulation is one thread).
/// </summary>
public sealed class InMemoryMerkezStore : IMerkezStore, IOutboxStore
{
    private readonly bool _checkVersion;
    private readonly HashSet<Guid> _inbox = [];
    private readonly List<OutboxEntry> _outbox = [];
    private readonly HashSet<long> _published = [];
    private long _nextOutboxId = 1;

    /// <param name="checkVersion">
    /// False turns off the optimistic concurrency check, which is what a plain read-modify-write does. Only
    /// tests use it, to show the lost update it causes.
    /// </param>
    public InMemoryMerkezStore(StockItem initial, bool checkVersion = true)
    {
        Sku = initial.Sku;
        OnHand = initial.OnHand;
        Reserved = initial.Reserved;
        Version = initial.Version;
        _checkVersion = checkVersion;
    }

    public string Sku { get; }

    public int OnHand { get; private set; }

    public int Reserved { get; private set; }

    public int Version { get; private set; }

    public int Available => OnHand - Reserved;

    public int PendingOutboxCount => _outbox.Count - _published.Count;

    public ValueTask<bool> WasProcessedAsync(Guid messageId, CancellationToken cancellationToken) =>
        ValueTask.FromResult(_inbox.Contains(messageId));

    public ValueTask<StockItem> LoadStockAsync(CancellationToken cancellationToken) =>
        ValueTask.FromResult(StockItem.Rehydrate(Sku, OnHand, Reserved, Version));

    public ValueTask CommitAsync(IntakeCommit commit, CancellationToken cancellationToken)
    {
        if (commit.InboxMessageId is { } messageId && _inbox.Contains(messageId))
        {
            throw new DuplicateMessageException(messageId);
        }

        var stock = commit.Stock;
        if (stock.HasChanges)
        {
            if (_checkVersion && Version != stock.OriginalVersion)
            {
                throw new ConcurrencyConflictException(stock.OriginalVersion);
            }

            OnHand = stock.OnHand;
            Reserved = stock.Reserved;
            Version = stock.Version;
        }

        foreach (var message in commit.OutboxEvents)
        {
            _outbox.Add(new OutboxEntry(_nextOutboxId++, message));
        }

        if (commit.InboxMessageId is { } id)
        {
            _inbox.Add(id);
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask<IReadOnlyList<OutboxEntry>> GetPendingAsync(int maxCount, CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboxEntry> pending = _outbox.Where(e => !_published.Contains(e.Id)).Take(maxCount).ToList();
        return ValueTask.FromResult(pending);
    }

    public ValueTask MarkPublishedAsync(long entryId, CancellationToken cancellationToken)
    {
        _published.Add(entryId);
        return ValueTask.CompletedTask;
    }

    /// <summary>Stock as seen by a poll: available and version.</summary>
    public (int Available, int Version) ReadStockLevel() => (Available, Version);
}
