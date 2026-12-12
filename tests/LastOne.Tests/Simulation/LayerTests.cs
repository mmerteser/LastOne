using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Scenario;

namespace LastOne.Tests.Simulation;

/// <summary>
/// What each layer fixes and what it leaves open, checked over many seeds so no single lucky run carries a
/// claim.
/// </summary>
public sealed class LayerTests
{
    [Fact]
    public void Layer_0_oversells_on_every_seed()
    {
        var runs = Runs.AcrossSeeds(level: 0);

        Assert.All(runs, m => Assert.True(m.Oversell > 0));
        Assert.All(runs, m => Assert.Equal(m.Oversell, m.Cancelled)); // every oversold order is cancelled
    }

    [Fact]
    public void Layer_1_narrows_the_window_but_a_burst_still_oversells()
    {
        var polling = Runs.AcrossSeeds(level: 0);
        var events = Runs.AcrossSeeds(level: 1);

        Assert.True(events.Average(m => m.Oversell) < polling.Average(m => m.Oversell) / 1.5);
        Assert.True(events.Count(m => m.Oversell > 0) > Runs.SeedCount / 2);
    }

    [Theory]
    [MemberData(nameof(Runs.AllFaults), MemberType = typeof(Runs))]
    public void From_layer_2_on_nothing_is_oversold_whatever_the_fault(FaultKind fault)
    {
        for (var level = 2; level <= 4; level++)
        {
            Assert.All(Runs.AcrossSeeds(level, fault), m => Assert.Equal(0, m.Oversell));
        }
    }

    [Fact]
    public void Layer_2_without_an_outbox_loses_events_when_the_broker_is_down()
    {
        var runs = Runs.AcrossSeeds(level: 2, FaultKind.BrokerDown);

        Assert.All(runs, m =>
        {
            Assert.Equal(0, m.Oversell);
            Assert.True(m.LostEvents > 0);
            Assert.True(m.Cancelled > 0); // orders waited for a verdict that was never sent
            Assert.True(m.MissedSales > 0); // and the units reserved for them stayed on the shelf
        });
    }

    [Fact]
    public void Layer_3_delivers_every_event_once_the_broker_is_back()
    {
        var settings = new ScenarioSettings();
        var runs = Runs.AcrossSeeds(level: 3, FaultKind.BrokerDown);

        Assert.All(runs, m =>
        {
            Assert.Equal(0, m.LostEvents);
            Assert.Equal(0, m.Cancelled);
            Assert.Equal(0, m.MissedSales);
            // Reliable, not fast: someone waited for the outage to end.
            Assert.True(m.MaxLatencyMs >= settings.Faults.BrokerDownForMs - settings.Faults.BrokerDownAtMs);
        });
    }

    [Fact]
    public void Layer_3_without_an_inbox_takes_a_unit_twice_for_repeated_messages()
    {
        var runs = Runs.AcrossSeeds(level: 3, FaultKind.Duplicate);

        Assert.Contains(runs, m => m.DoubleTakes > 0);
        Assert.True(runs.Count(m => m.MissedSales > 0) > Runs.SeedCount / 2);
    }

    [Theory]
    [MemberData(nameof(Runs.AllFaults), MemberType = typeof(Runs))]
    public void With_outbox_and_inbox_every_fault_ends_with_zero_damage(FaultKind fault)
    {
        Assert.All(Runs.AcrossSeeds(level: 4, fault), m =>
        {
            Assert.Equal(0, m.Oversell);
            Assert.Equal(0, m.Cancelled);
            Assert.Equal(0, m.MissedSales);
            Assert.Equal(0, m.LostEvents);
            Assert.Equal(0, m.DoubleTakes);
            Assert.Equal(0, m.Unanswered);
        });
    }

    [Fact]
    public void Layer_4_recognizes_the_repeats_it_ignores()
    {
        var runs = Runs.AcrossSeeds(level: 4, FaultKind.Duplicate);

        Assert.True(runs.Sum(m => m.DuplicatesSkipped) > 0);
    }

    [Fact]
    public void An_inbox_without_an_outbox_turns_a_crash_into_a_silent_loss()
    {
        // The crash lands after the commit and before the publish. The retry is then recognized as a repeat
        // and skipped, so the event that never went out is never sent at all.
        var template = new ScenarioSettings
        {
            Layers = new LayerSet(StockEvents: true, CentralReservation: true, Outbox: false, Inbox: true),
            Fault = FaultKind.ConsumerCrash,
        };

        Assert.All(Runs.AcrossSeeds(template), m => Assert.True(m.Cancelled > 0));
    }

    [Fact]
    public void Reservation_without_the_version_check_oversells_through_lost_updates()
    {
        var template = new ScenarioSettings { Layers = LayerSet.UpTo(4), OptimisticConcurrency = false };

        var runs = Runs.AcrossSeeds(template);

        Assert.True(runs.Count(m => m.Oversell > 0) > Runs.SeedCount / 2);
        Assert.All(Runs.AcrossSeeds(template with { OptimisticConcurrency = true }), m => Assert.Equal(0, m.Oversell));
    }

    [Fact]
    public void Concurrency_conflicts_happen_and_are_retried()
    {
        Assert.True(Runs.AcrossSeeds(level: 4).Sum(m => m.Conflicts) > 0);
    }
}
