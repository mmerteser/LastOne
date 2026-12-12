using LastOne.Api.Runs;
using LastOne.Simulation;
using LastOne.Simulation.Scenario;

namespace LastOne.Api.Tests;

public sealed class PacerTests
{
    [Fact]
    public void Every_event_is_sent_once_and_in_order()
    {
        var events = ScenarioRunner.Run(new ScenarioSettings { Fault = FaultKind.BrokerDown }).Events;

        var sent = Pacer.Plan(events, speed: 1).SelectMany(s => s.Batch).ToList();

        Assert.Equal(events, sent);
    }

    [Fact]
    public void Quiet_stretches_are_skipped_and_announced()
    {
        // Layer 2 with the broker down: orders wait 30 s for verdicts that never come.
        var events = ScenarioRunner.Run(new ScenarioSettings
        {
            Layers = LastOne.Application.LayerSet.UpTo(2),
            Fault = FaultKind.BrokerDown,
        }).Events;

        var steps = Pacer.Plan(events, speed: 1).ToList();

        Assert.Contains(steps, s => s.Skipped is { } span && span.ToMs - span.FromMs > 10_000);
        Assert.True(steps.Sum(s => s.DelayMs) < events[^1].T / 2); // far less wall time than virtual time
        Assert.All(steps, s => Assert.All(s.Batch, e => Assert.True(e.T <= s.VirtualNow)));
    }
}
