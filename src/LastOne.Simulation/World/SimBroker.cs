using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Domain;
using LastOne.Simulation.Engine;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Simulation.World;

/// <summary>
/// The message broker between Merkez and the marketplaces. Queues are durable: while the broker is down it
/// refuses new publishes but keeps what it already holds, and delivers that when it comes back. Delivery is at
/// least once; the duplicate fault makes the "at least" visible.
/// </summary>
internal sealed class SimBroker(
    Scheduler scheduler,
    Trace trace,
    ScenarioSettings settings,
    SimRandom random,
    NetworkDelay delay)
{
    private readonly List<(MerkezEvent Message, MarketplaceId To, bool Duplicate)> _held = [];
    private readonly Dictionary<MarketplaceId, Action<MerkezEvent>> _consumers = [];
    private int _inFlight;

    public bool IsDown { get; private set; }

    /// <summary>Nothing published is still on its way.</summary>
    public bool IsIdle => _inFlight == 0;

    public void Subscribe(MarketplaceId marketplace, Action<MerkezEvent> consumer) => _consumers[marketplace] = consumer;

    /// <summary>A publisher handle that tags what it publishes with its source (direct or outbox).</summary>
    public IEventPublisher PublisherFor(string source) => new Port(this, source);

    public void GoDown()
    {
        IsDown = true;
        trace.Add(TraceKinds.BrokerDown);
    }

    public void ComeUp()
    {
        IsDown = false;
        trace.Add(TraceKinds.BrokerUp);
        foreach (var (message, to, duplicate) in _held)
        {
            scheduler.After(Latency(), () => Deliver(message, to, duplicate));
        }

        _held.Clear();
    }

    private void Publish(MerkezEvent message, string source)
    {
        if (IsDown)
        {
            throw new TransportUnavailableException("Broker is down.");
        }

        trace.Add(TraceKinds.BusPublished, e => e with
        {
            Message = SimIds.ToNumber(message.EventId),
            MessageKind = Names.Of(message.Kind),
            Marketplace = message.Recipient is { } r ? Names.Of(r) : null,
            Order = message.Order?.Number,
            Note = source,
        });

        var recipients = message.Recipient is { } recipient ? [recipient] : Enum.GetValues<MarketplaceId>();
        foreach (var to in recipients)
        {
            Schedule(message, to, duplicate: false);
            if (settings.Fault == FaultKind.Duplicate && random.Chance(settings.Faults.DuplicateChance))
            {
                Schedule(message, to, duplicate: true);
            }
        }
    }

    private void Schedule(MerkezEvent message, MarketplaceId to, bool duplicate)
    {
        _inFlight++;
        scheduler.After(Latency(), () => Deliver(message, to, duplicate));
    }

    private void Deliver(MerkezEvent message, MarketplaceId to, bool duplicate)
    {
        if (IsDown)
        {
            _held.Add((message, to, duplicate));
            return;
        }

        _inFlight--;
        trace.Add(TraceKinds.BusDelivered, e => e with
        {
            Message = SimIds.ToNumber(message.EventId),
            MessageKind = Names.Of(message.Kind),
            Marketplace = Names.Of(to),
            Order = message.Order?.Number,
            Duplicate = duplicate ? true : null,
        });
        _consumers[to](message);
    }

    private int Latency() => settings.Timing.Broker.Draw(random) + delay.Extra();

    private sealed class Port(SimBroker broker, string source) : IEventPublisher
    {
        public ValueTask PublishAsync(MerkezEvent message, CancellationToken cancellationToken)
        {
            broker.Publish(message, source);
            return ValueTask.CompletedTask;
        }
    }
}
