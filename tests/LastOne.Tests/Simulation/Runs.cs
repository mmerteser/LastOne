using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Tests.Simulation;

/// <summary>Helpers for running many seeds; every run is deterministic, so so is every test.</summary>
internal static class Runs
{
    public const int SeedCount = 40;

    public static IEnumerable<int> Seeds => Enumerable.Range(1, SeedCount);

    public static RunMetrics Measure(int level, FaultKind fault = FaultKind.None, int seed = 42, int safetyStock = 0) =>
        ScenarioRunner.Run(new ScenarioSettings
        {
            Seed = seed,
            Layers = LayerSet.UpTo(level),
            Fault = fault,
            SafetyStock = safetyStock,
        }).Metrics;

    public static List<RunMetrics> AcrossSeeds(int level, FaultKind fault = FaultKind.None, int safetyStock = 0) =>
        Seeds.Select(seed => Measure(level, fault, seed, safetyStock)).ToList();

    public static List<RunMetrics> AcrossSeeds(ScenarioSettings template) =>
        Seeds.Select(seed => ScenarioRunner.Run(template with { Seed = seed }).Metrics).ToList();

    public static TheoryData<FaultKind> AllFaults() => new(Enum.GetValues<FaultKind>());
}
