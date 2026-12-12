using LastOne.Application;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Outbox;
using LastOne.Domain;
using LastOne.Simulation.Engine;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Simulation.World;

/// <summary>
/// Merkez, the ERP: it receives order webhooks, runs the shared <see cref="OrderIntakeHandler"/> with database
/// latency between its steps, answers polls and, with the outbox on, runs the <see cref="OutboxRelay"/>.
/// Several requests are worked on at once, which is where optimistic concurrency earns its keep.
/// </summary>
internal sealed class MerkezNode
{
    private readonly Scheduler _scheduler;
    private readonly Trace _trace;
    private readonly ScenarioSettings _settings;
    private readonly SimRandom _random;
    private readonly OrderIntakeHandler _handler;
    private readonly OutboxRelay _relay;
    private readonly Queue<Request> _waiting = new();
    private readonly HashSet<int> _crashAfter;
    private int _busy;
    private int _commits;
    private int _epoch;

    public MerkezNode(Scheduler scheduler, Trace trace, ScenarioSettings settings, SimRandom random, SimBroker broker, SimIds ids)
    {
        _scheduler = scheduler;
        _trace = trace;
        _settings = settings;
        _random = random;
        Store = new InMemoryMerkezStore(
            StockItem.Create(ScenarioSettings.Sku, settings.InitialStock),
            checkVersion: settings.OptimisticConcurrency);
        _handler = new OrderIntakeHandler(Store, broker.PublisherFor("direct"), settings.Layers, ids.Next);
        _relay = new OutboxRelay(Store, broker.PublisherFor("outbox"));
        _crashAfter = settings.Fault == FaultKind.ConsumerCrash ? [.. settings.Faults.CrashAfterCommits] : [];
    }

    public InMemoryMerkezStore Store { get; }

    public bool IsDown { get; private set; }

    public bool IsIdle => _busy == 0 && _waiting.Count == 0;

    /// <summary>Orders whose unit Merkez booked or reserved (each counted once).</summary>
    public HashSet<OrderRef> CommittedOrders { get; } = [];

    /// <summary>Units taken from stock, including those taken twice for the same order.</summary>
    public int UnitsTaken { get; private set; }

    /// <summary>A webhook arrives. <paramref name="answer"/> is called with true (202) or false (error).</summary>
    public void Receive(OrderMessage message, Action<bool> answer)
    {
        if (IsDown)
        {
            answer(false);
            return;
        }

        _trace.Add(TraceKinds.HttpReceived, e => e with
        {
            Message = SimIds.ToNumber(message.MessageId),
            Order = message.Order.Number,
            Marketplace = Names.Of(message.Order.Marketplace),
            MessageKind = Names.Of(message.Intent),
        });
        _waiting.Enqueue(new Request(message, answer, _epoch));
        Pump();
    }

    /// <summary>A poll: the current available quantity and version, or null while Merkez is down.</summary>
    public (int Available, int Version)? Poll() => IsDown ? null : (Store.Available, Store.Version);

    /// <summary>One pass of the outbox relay; skipped while Merkez is down.</summary>
    public void RelayOutbox()
    {
        if (!IsDown && Store.PendingOutboxCount > 0)
        {
            Sync.Run(_relay.PublishPendingAsync(_settings.Timing.OutboxBatchSize, CancellationToken.None));
        }
    }

    private void Pump()
    {
        while (_busy < _settings.Timing.MerkezWorkers && _waiting.Count > 0)
        {
            _busy++;
            Attempt(_waiting.Dequeue(), attempt: 1);
        }
    }

    private void Attempt(Request request, int attempt) =>
        _scheduler.After(_settings.Timing.DbRead.Draw(_random), () =>
        {
            if (request.Epoch != _epoch)
            {
                return; // Merkez crashed while this request was in progress.
            }

            var prepared = Sync.Run(_handler.PrepareAsync(request.Message, CancellationToken.None));
            if (prepared.IsDuplicate)
            {
                TraceDuplicate(request.Message);
                Finish(request, accepted: true);
                return;
            }

            _scheduler.After(_settings.Timing.DbWrite.Draw(_random), () => Commit(request, prepared, attempt));
        });

    private void Commit(Request request, IntakeAttempt prepared, int attempt)
    {
        if (request.Epoch != _epoch)
        {
            return;
        }

        switch (Sync.Run(_handler.CommitAsync(prepared, CancellationToken.None)))
        {
            case CommitOutcome.Duplicate:
                TraceDuplicate(request.Message);
                Finish(request, accepted: true);
                return;

            case CommitOutcome.Conflict:
                _trace.Add(TraceKinds.MerkezConflict, e => e with
                {
                    Message = SimIds.ToNumber(request.Message.MessageId),
                    Order = request.Message.Order.Number,
                    Version = prepared.Stock!.OriginalVersion,
                });
                if (attempt < _settings.Timing.MaxCommitAttempts)
                {
                    _scheduler.After(_settings.Timing.ConflictBackoff.Draw(_random), () => Attempt(request, attempt + 1));
                }
                else
                {
                    Finish(request, accepted: false);
                }

                return;

            case CommitOutcome.Committed:
                OnCommitted(request, prepared);
                return;
        }
    }

    private void OnCommitted(Request request, IntakeAttempt prepared)
    {
        _commits++;
        var stockEvent = prepared.StockEvent!;
        if (stockEvent.ChangedStock)
        {
            UnitsTaken++;
            CommittedOrders.Add(stockEvent.Order);
        }

        _trace.Add(TraceKinds.MerkezCommitted, e => e with
        {
            Message = SimIds.ToNumber(request.Message.MessageId),
            Order = stockEvent.Order.Number,
            Marketplace = Names.Of(stockEvent.Order.Marketplace),
            MessageKind = Names.Of(prepared.Events[0].Kind),
            Available = Store.Available,
            Reserved = Store.Reserved,
            Version = Store.Version,
        });
        if (_settings.Layers.Outbox)
        {
            _trace.Add(TraceKinds.OutboxStored, e => e with { Count = prepared.Events.Count });
        }

        if (_crashAfter.Contains(_commits))
        {
            Crash(); // after the commit, before publishing and answering: the window the outbox and inbox close
            return;
        }

        foreach (var lost in Sync.Run(_handler.PublishDirectAsync(prepared, CancellationToken.None)))
        {
            _trace.Add(TraceKinds.BusLost, e => e with
            {
                Message = SimIds.ToNumber(lost.EventId),
                MessageKind = Names.Of(lost.Kind),
                Order = lost.Order?.Number,
            });
        }

        Finish(request, accepted: true);
    }

    private void TraceDuplicate(OrderMessage message) =>
        _trace.Add(TraceKinds.MerkezDuplicate, e => e with
        {
            Message = SimIds.ToNumber(message.MessageId),
            Order = message.Order.Number,
            Marketplace = Names.Of(message.Order.Marketplace),
        });

    private void Finish(Request request, bool accepted)
    {
        _busy--;
        request.Answer(accepted);
        Pump();
    }

    private void Crash()
    {
        IsDown = true;
        _epoch++;
        _busy = 0;
        _waiting.Clear(); // requests in progress get no answer; their senders time out and try again
        _trace.Add(TraceKinds.MerkezCrashed);
        _scheduler.After(_settings.Faults.RestartMs, () =>
        {
            IsDown = false;
            _trace.Add(TraceKinds.MerkezRestarted);
        });
    }

    private sealed record Request(OrderMessage Message, Action<bool> Answer, int Epoch);
}
