using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Tests.Simulation;

public sealed class DeterminismTests
{
    [Theory]
    [MemberData(nameof(Runs.AllFaults), MemberType = typeof(Runs))]
    public void The_same_seed_and_scenario_give_the_same_recording(FaultKind fault)
    {
        var settings = new ScenarioSettings { Seed = 7, Layers = LayerSet.UpTo(3), Fault = fault };

        var first = RunJson.Serialize(ScenarioRunner.Run(settings));
        var second = RunJson.Serialize(ScenarioRunner.Run(settings));

        Assert.Equal(first, second);
    }

    [Fact]
    public void A_different_seed_gives_a_different_run()
    {
        var a = ScenarioRunner.Run(new ScenarioSettings { Seed = 1 });
        var b = ScenarioRunner.Run(new ScenarioSettings { Seed = 2 });

        Assert.NotEqual(RunJson.Serialize(a), RunJson.Serialize(b));
    }

    [Fact]
    public void Every_layer_and_fault_faces_the_same_customers()
    {
        static string Arrivals(ScenarioSettings s) => string.Join(',', ScenarioRunner.Run(s).Events
            .Where(e => e.K is TraceKinds.OrderPlaced or TraceKinds.CustomerTurnedAway)
            .Select(e => $"{e.T}:{e.Order}:{e.Marketplace}"));

        var baseline = Customers.Arrivals(new ScenarioSettings());
        foreach (var level in Enumerable.Range(0, 5))
        {
            foreach (var fault in Enum.GetValues<FaultKind>())
            {
                var run = Arrivals(new ScenarioSettings { Layers = LayerSet.UpTo(level), Fault = fault });
                Assert.Equal(
                    string.Join(',', baseline.Select(a => $"{a.AtMs}:{a.Customer}:{a.Marketplace.ToString().ToLowerInvariant()}")),
                    run);
            }
        }
    }

    [Fact]
    public void A_recording_survives_a_round_trip_through_json()
    {
        var record = ScenarioRunner.Run(new ScenarioSettings { Layers = LayerSet.UpTo(4), Fault = FaultKind.Duplicate });

        var json = RunJson.Serialize(record);
        var back = RunJson.Deserialize(json);

        Assert.Equal(json, RunJson.Serialize(back));
        Assert.Equal(RunRecord.CurrentSchema, back.Schema);
    }

    [Fact]
    public void Every_customer_ends_up_somewhere()
    {
        foreach (var fault in Enum.GetValues<FaultKind>())
        {
            var m = Runs.Measure(level: 2, fault);
            Assert.Equal(m.Customers, m.TurnedAway + m.Placed);
        }
    }
}
