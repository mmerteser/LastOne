using LastOne.Domain;
using LastOne.Simulation.Engine;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;
using LastOne.Simulation.World;

namespace LastOne.Simulation;

/// <summary>
/// Builds the world for a scenario and runs it to the end on a virtual clock. Deterministic: the same
/// <see cref="ScenarioSettings"/> always give the same <see cref="RunRecord"/>.
/// </summary>
public static class ScenarioRunner
{
    private const int QuiescenceCheckMs = 100;
    private const int HorizonMs = 300_000;

    public static RunRecord Run(ScenarioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();

        var scheduler = new Scheduler();
        var trace = new Trace(scheduler);
        var ids = new SimIds();
        var delay = new NetworkDelay(settings, SimRandom.Stream(settings.Seed, "delay"));
        var broker = new SimBroker(scheduler, trace, settings, SimRandom.Stream(settings.Seed, "broker"), delay);
        var merkez = new MerkezNode(scheduler, trace, settings, SimRandom.Stream(settings.Seed, "merkez"), broker, ids);
        var marketplaces = Enum.GetValues<MarketplaceId>()
            .Select(id => new MarketplaceNode(
                id, scheduler, trace, settings, SimRandom.Stream(settings.Seed, $"marketplace.{id}"), delay, merkez, ids))
            .ToList();
        foreach (var marketplace in marketplaces)
        {
            broker.Subscribe(marketplace.Id, marketplace.OnEvent);
        }

        var arrivals = Customers.Arrivals(settings);
        var finished = false;
        bool Running() => !finished;

        foreach (var arrival in arrivals)
        {
            scheduler.At(arrival.AtMs, () => marketplaces[(int)arrival.Marketplace].CustomerArrives(arrival.Customer));
        }

        var pollStart = SimRandom.Stream(settings.Seed, "polling");
        foreach (var marketplace in marketplaces)
        {
            marketplace.StartPolling(Running, pollStart.Between(0, settings.Timing.PollIntervalMs - 1));
        }

        if (settings.Layers.Outbox)
        {
            Repeat(scheduler, settings.Timing.OutboxPollMs, Running, merkez.RelayOutbox);
        }

        if (settings.Fault == FaultKind.BrokerDown)
        {
            scheduler.At(settings.Faults.BrokerDownAtMs, broker.GoDown);
            scheduler.At(settings.Faults.BrokerDownAtMs + settings.Faults.BrokerDownForMs, broker.ComeUp);
        }

        var lastArrival = arrivals[^1].AtMs;
        Repeat(scheduler, QuiescenceCheckMs, Running, () =>
        {
            var settled = scheduler.Now > lastArrival
                && marketplaces.All(m => m.RequestsInFlight == 0 && m.Orders.All(o => o.IsSettled))
                && merkez.IsIdle && !merkez.IsDown && broker.IsIdle && !broker.IsDown
                && merkez.Store.PendingOutboxCount == 0;
            if (settled)
            {
                finished = true;
                scheduler.Stop();
            }
        });

        scheduler.Run(HorizonMs);
        var metrics = Measure(settings, trace, merkez, marketplaces, scheduler.Now);
        return new RunRecord(RunRecord.CurrentSchema, settings, metrics, trace.Events);
    }

    private static void Repeat(Scheduler scheduler, int everyMs, Func<bool> keepGoing, Action action)
    {
        void Tick()
        {
            if (!keepGoing())
            {
                return;
            }

            action();
            scheduler.After(everyMs, Tick);
        }

        scheduler.After(everyMs, Tick);
    }

    private static RunMetrics Measure(
        ScenarioSettings settings,
        Trace trace,
        MerkezNode merkez,
        IReadOnlyList<MarketplaceNode> marketplaces,
        long now)
    {
        var orders = marketplaces.SelectMany(m => m.Orders).ToList();
        var confirmed = orders.Count(o => o.WasConfirmed);
        var cancelled = orders.Count(o => o.State == OrderState.Cancelled);
        var latencies = orders.Select(o => (o.SettledAt ?? now) - o.PlacedAt).ToList();

        // A unit is sold for good when Merkez took it for an order and that order ended up confirmed.
        var keptSales = merkez.CommittedOrders.Count(r =>
            orders.Single(o => o.Ref == r).State == OrderState.Confirmed);
        var wantedMore = settings.Customers - keptSales;

        return new RunMetrics(
            Customers: settings.Customers,
            TurnedAway: trace.Count(TraceKinds.CustomerTurnedAway),
            Placed: orders.Count,
            Confirmed: confirmed,
            Rejected: orders.Count(o => o.State == OrderState.Rejected),
            Cancelled: cancelled,
            Unanswered: trace.Count(TraceKinds.OrderUnanswered),
            Oversell: Math.Max(0, confirmed - settings.InitialStock),
            MissedSales: Math.Min(wantedMore, Math.Max(0, settings.InitialStock - keptSales)),
            AverageLatencyMs: latencies.Count == 0 ? 0 : (int)Math.Round(latencies.Average()),
            MaxLatencyMs: latencies.Count == 0 ? 0 : (int)latencies.Max(),
            LostEvents: trace.Count(TraceKinds.BusLost),
            DuplicateDeliveries: trace.Events.Count(e => e.Duplicate == true),
            Conflicts: trace.Count(TraceKinds.MerkezConflict),
            DuplicatesSkipped: trace.Count(TraceKinds.MerkezDuplicate),
            DoubleTakes: merkez.UnitsTaken - merkez.CommittedOrders.Count,
            DurationMs: now);
    }
}
