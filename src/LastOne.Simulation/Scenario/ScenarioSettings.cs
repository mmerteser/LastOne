using LastOne.Application;
using LastOne.Domain;

namespace LastOne.Simulation.Scenario;

/// <summary>Everything that decides a run. Same settings, same recording.</summary>
public sealed record ScenarioSettings
{
    public const string Sku = "LO-CEZVE-01";

    public int Seed { get; init; } = 42;

    public int InitialStock { get; init; } = 5;

    public int Customers { get; init; } = 100;

    /// <summary>All customers arrive within this window: the "simultaneous" burst.</summary>
    public int BurstWindowMs { get; init; } = 1_500;

    public LayerSet Layers { get; init; } = LayerSet.UpTo(0);

    /// <summary>Units hidden from the marketplaces (the business-side shortcut). Zero means off.</summary>
    public int SafetyStock { get; init; }

    public FaultKind Fault { get; init; } = FaultKind.None;

    /// <summary>
    /// Merkez's version check on the stock row. Always on in the product; tests switch it off to show the lost
    /// update a plain read-modify-write causes.
    /// </summary>
    public bool OptimisticConcurrency { get; init; } = true;

    /// <summary>Share of customers per marketplace, in the order of <see cref="MarketplaceId"/>.</summary>
    public IReadOnlyList<int> MarketplaceWeights { get; init; } = [45, 35, 20];

    public Timing Timing { get; init; } = new();

    public FaultSettings Faults { get; init; } = new();

    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(InitialStock);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(InitialStock, 1_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(Customers, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Customers, 2_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(BurstWindowMs, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(SafetyStock);
        if (MarketplaceWeights.Count != Enum.GetValues<MarketplaceId>().Length || MarketplaceWeights.Any(w => w < 0)
            || MarketplaceWeights.Sum() == 0)
        {
            throw new ArgumentException("One non-negative weight per marketplace is needed.", nameof(MarketplaceWeights));
        }
    }
}
