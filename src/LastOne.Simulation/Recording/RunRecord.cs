using LastOne.Simulation.Scenario;

namespace LastOne.Simulation.Recording;

/// <summary>A whole run: what was asked, what was measured, and every event in order.</summary>
public sealed record RunRecord(
    string Schema,
    ScenarioSettings Scenario,
    RunMetrics Metrics,
    IReadOnlyList<TraceEvent> Events)
{
    public const string CurrentSchema = "lastone.run/1";
}
