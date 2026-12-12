using LastOne.Domain;
using LastOne.Simulation.Engine;

namespace LastOne.Simulation.Scenario;

public sealed record CustomerArrival(int Customer, long AtMs, MarketplaceId Marketplace);

/// <summary>
/// The burst: every customer arrives at a random moment inside the window, at a marketplace picked by weight.
/// Drawn from its own stream, so every layer and fault faces exactly the same customers.
/// </summary>
public static class Customers
{
    public static IReadOnlyList<CustomerArrival> Arrivals(ScenarioSettings settings)
    {
        var random = SimRandom.Stream(settings.Seed, "customers");
        var total = settings.MarketplaceWeights.Sum();
        var drawn = new List<(long At, MarketplaceId Marketplace)>(settings.Customers);
        for (var i = 0; i < settings.Customers; i++)
        {
            var at = random.Between(0, settings.BurstWindowMs - 1);
            var pick = random.Between(0, total - 1);
            var marketplace = 0;
            while (pick >= settings.MarketplaceWeights[marketplace])
            {
                pick -= settings.MarketplaceWeights[marketplace];
                marketplace++;
            }

            drawn.Add((at, (MarketplaceId)marketplace));
        }

        return drawn
            .OrderBy(d => d.At)
            .Select((d, index) => new CustomerArrival(index + 1, d.At, d.Marketplace))
            .ToList();
    }
}
