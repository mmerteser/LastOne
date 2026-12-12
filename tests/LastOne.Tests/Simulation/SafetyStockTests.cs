using LastOne.Application;
using LastOne.Simulation.Scenario;

namespace LastOne.Tests.Simulation;

/// <summary>The business shortcut: hide a few units. It trades oversell for missed sales.</summary>
public sealed class SafetyStockTests
{
    [Fact]
    public void In_a_burst_it_reduces_oversell_without_ending_it()
    {
        var plain = Runs.AcrossSeeds(level: 0);
        var hidden = Runs.AcrossSeeds(level: 0, safetyStock: 2);

        Assert.True(hidden.Average(m => m.Oversell) < plain.Average(m => m.Oversell) / 2);
        Assert.All(hidden, m => Assert.True(m.Oversell > 0));
    }

    [Fact]
    public void With_spread_out_demand_it_leaves_units_unsold()
    {
        var spread = new ScenarioSettings { BurstWindowMs = 20_000, Layers = LayerSet.UpTo(1) };

        var plain = Runs.AcrossSeeds(spread);
        var hidden = Runs.AcrossSeeds(spread with { SafetyStock = 2 });

        Assert.All(plain, m => Assert.Equal(0, m.MissedSales));
        Assert.True(hidden.Average(m => m.MissedSales) >= 1);
        Assert.True(hidden.Average(m => m.Oversell) < plain.Average(m => m.Oversell));
    }

    [Fact]
    public void On_top_of_outbox_and_inbox_it_only_costs_sales()
    {
        var spread = new ScenarioSettings { BurstWindowMs = 20_000, Layers = LayerSet.UpTo(4) };

        var hidden = Runs.AcrossSeeds(spread with { SafetyStock = 2 });

        Assert.All(hidden, m => Assert.Equal(0, m.Oversell));
        Assert.True(hidden.Average(m => m.MissedSales) >= 1);
    }
}
