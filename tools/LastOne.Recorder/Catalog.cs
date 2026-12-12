using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Recorder;

/// <summary>Every recording the replay needs, plus the many-seed averages shown next to them.</summary>
internal sealed record Catalog(IReadOnlyList<(RecordingEntry Entry, RunRecord Record)> Recordings, RecordingIndex Index)
{
    public static readonly int[] SafetyStockOptions = [0, 2];

    /// <summary>Demand spread over this window shows what safety stock costs outside a burst.</summary>
    public const int SpreadWindowMs = 20_000;

    public static Catalog Build(int seed, int seeds)
    {
        var recordings = new List<(RecordingEntry, RunRecord)>();
        var averages = new List<SeedAverage>();
        foreach (var fault in Enum.GetValues<FaultKind>())
        {
            foreach (var safetyStock in SafetyStockOptions)
            {
                for (var level = 0; level <= LayerSet.MaxLevel; level++)
                {
                    var settings = new ScenarioSettings
                    {
                        Seed = seed,
                        Layers = LayerSet.UpTo(level),
                        Fault = fault,
                        SafetyStock = safetyStock,
                    };
                    var record = ScenarioRunner.Run(settings);
                    var entry = new RecordingEntry(FileName(level, fault, safetyStock), level, fault, safetyStock, record.Metrics);
                    recordings.Add((entry, record));
                    averages.Add(Average(settings, seeds, "burst"));
                }
            }
        }

        var safety = new List<SeedAverage>();
        foreach (var safetyStock in new[] { 0, 1, 2 })
        {
            foreach (var level in new[] { 0, 1, 4 })
            {
                var burst = new ScenarioSettings { Layers = LayerSet.UpTo(level), SafetyStock = safetyStock };
                safety.Add(Average(burst, seeds, "burst"));
                safety.Add(Average(burst with { BurstWindowMs = SpreadWindowMs }, seeds, "spread"));
            }
        }

        var index = new RecordingIndex(
            Schema: "lastone.index/1",
            Seed: seed,
            Seeds: seeds,
            Recordings: recordings.Select(r => r.Item1).ToList(),
            Averages: averages,
            SafetyStudy: safety);
        return new Catalog(recordings, index);
    }

    public static string FileName(int level, FaultKind fault, int safetyStock) =>
        $"l{level}-{Camel(fault)}-g{safetyStock}.json";

    private static string Camel(FaultKind fault)
    {
        var name = fault.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static SeedAverage Average(ScenarioSettings template, int seeds, string load)
    {
        var runs = Enumerable.Range(1, seeds).Select(s => ScenarioRunner.Run(template with { Seed = s }).Metrics).ToList();
        return new SeedAverage(
            template.Layers.Level,
            template.Fault,
            template.SafetyStock,
            load,
            template.BurstWindowMs,
            Oversell: Math.Round(runs.Average(m => m.Oversell), 2),
            Cancelled: Math.Round(runs.Average(m => m.Cancelled), 2),
            MissedSales: Math.Round(runs.Average(m => m.MissedSales), 2),
            AverageLatencyMs: (int)Math.Round(runs.Average(m => m.AverageLatencyMs)),
            MaxLatencyMs: runs.Max(m => m.MaxLatencyMs),
            RunsWithOversell: runs.Count(m => m.Oversell > 0));
    }
}

internal sealed record RecordingEntry(string File, int Level, FaultKind Fault, int SafetyStock, RunMetrics Metrics);

/// <summary>Averages over seeds 1..N for one scenario.</summary>
internal sealed record SeedAverage(
    int Level,
    FaultKind Fault,
    int SafetyStock,
    string Load,
    int BurstWindowMs,
    double Oversell,
    double Cancelled,
    double MissedSales,
    int AverageLatencyMs,
    int MaxLatencyMs,
    int RunsWithOversell);

internal sealed record RecordingIndex(
    string Schema,
    int Seed,
    int Seeds,
    IReadOnlyList<RecordingEntry> Recordings,
    IReadOnlyList<SeedAverage> Averages,
    IReadOnlyList<SeedAverage> SafetyStudy);
