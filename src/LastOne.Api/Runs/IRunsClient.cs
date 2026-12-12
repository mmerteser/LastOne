using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Api.Runs;

/// <summary>What the server pushes to every connected interface during a live run.</summary>
public interface IRunsClient
{
    Task RunStarted(RunHeader header);

    Task Events(RunBatch batch);

    Task RunFinished(RunFinished finished);
}

public sealed record RunHeader(string RunId, ScenarioSettings Scenario, double Speed, int TotalEvents, long DurationMs);

/// <param name="Skipped">Set when the server jumped over a quiet stretch before this batch.</param>
public sealed record RunBatch(string RunId, long VirtualNow, IReadOnlyList<TraceEvent> Events, SkippedSpan? Skipped);

/// <param name="Stopped">True when the run was cut short (a newer run or shutdown), not played to the end.</param>
public sealed record RunFinished(string RunId, RunMetrics Metrics, bool Stopped);
