using System.Collections.Concurrent;
using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Api.Runs;

public sealed record ComparisonRow(int Level, RunMetrics Metrics);

/// <summary>
/// Runs every layer for one fault and seed so the interface can put them side by side. Runs are
/// deterministic, so results are cached by their inputs (the key space is small and bounded).
/// </summary>
public sealed class ComparisonService
{
    private const int MaxCached = 500;
    private readonly ConcurrentDictionary<(FaultKind, int, int), IReadOnlyList<ComparisonRow>> _cache = new();

    public IReadOnlyList<ComparisonRow> Compare(FaultKind fault, int safetyStock, int seed)
    {
        if (_cache.TryGetValue((fault, safetyStock, seed), out var cached))
        {
            return cached;
        }

        var rows = Enumerable.Range(0, LayerSet.MaxLevel + 1)
            .Select(level => new ComparisonRow(level, ScenarioRunner.Run(new ScenarioSettings
            {
                Seed = seed,
                Layers = LayerSet.UpTo(level),
                SafetyStock = safetyStock,
                Fault = fault,
            }).Metrics))
            .ToList();
        if (_cache.Count < MaxCached)
        {
            _cache[(fault, safetyStock, seed)] = rows;
        }

        return rows;
    }
}
