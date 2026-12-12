using LastOne.Simulation;
using LastOne.Simulation.Recording;
using Microsoft.AspNetCore.SignalR;

namespace LastOne.Api.Runs;

public sealed record CurrentRun(RunHeader Header, IReadOnlyList<TraceEvent> EventsSoFar, RunMetrics? Metrics);

public enum StartStatus
{
    Started,
    Busy,
}

public sealed record StartResult(StartStatus Status, RunHeader? Header);

/// <summary>
/// Owns the one live run the server plays at a time. The simulation itself takes milliseconds; what takes
/// time is playing it to the clients at a watchable pace. Finished recordings are kept (a bounded number) so
/// they can be downloaded.
/// </summary>
public sealed class LiveRunCoordinator(
    IHubContext<RunsHub, IRunsClient> hub,
    TimeProvider time,
    ILogger<LiveRunCoordinator> logger) : IDisposable
{
    public const int KeptRecordings = 20;

    private readonly Lock _gate = new();
    private readonly Queue<string> _keptOrder = new();
    private readonly Dictionary<string, RunRecord> _kept = [];
    private Playback? _playback;

    public StartResult TryStart(RunRequest request)
    {
        lock (_gate)
        {
            if (_playback is { Finished: false })
            {
                return new StartResult(StartStatus.Busy, null);
            }

            var record = ScenarioRunner.Run(request.ToSettings());
            var runId = Guid.NewGuid().ToString("N")[..12];
            Keep(runId, record);
            var header = new RunHeader(runId, record.Scenario, request.Speed, record.Events.Count, record.Metrics.DurationMs);
            _playback?.Dispose();
            _playback = new Playback(header, record);
            var playback = _playback;
            _ = Task.Run(() => PlayAsync(playback));
            logger.LogInformation(
                "Run {RunId} started: level {Level}, fault {Fault}, seed {Seed}, {Events} events",
                runId,
                request.Level,
                request.Fault,
                request.Seed,
                record.Events.Count);
            return new StartResult(StartStatus.Started, header);
        }
    }

    public CurrentRun? Current()
    {
        lock (_gate)
        {
            return _playback is null
                ? null
                : new CurrentRun(
                    _playback.Header,
                    _playback.Record.Events.Take(_playback.Sent).ToList(),
                    _playback.Finished ? _playback.Record.Metrics : null);
        }
    }

    public RunRecord? Find(string runId)
    {
        lock (_gate)
        {
            return _kept.GetValueOrDefault(runId);
        }
    }

    public int KeptCount
    {
        get
        {
            lock (_gate)
            {
                return _kept.Count;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _playback?.Dispose();
        }
    }

    private void Keep(string runId, RunRecord record)
    {
        _kept[runId] = record;
        _keptOrder.Enqueue(runId);
        while (_keptOrder.Count > KeptRecordings)
        {
            _kept.Remove(_keptOrder.Dequeue());
        }
    }

    private async Task PlayAsync(Playback playback)
    {
        var token = playback.Cancellation.Token;
        var stopped = false;
        try
        {
            await hub.Clients.All.RunStarted(playback.Header);
            foreach (var step in Pacer.Plan(playback.Record.Events, playback.Header.Speed))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(step.DelayMs), time, token);
                lock (_gate)
                {
                    playback.Sent += step.Batch.Count;
                }

                await hub.Clients.All.Events(new RunBatch(playback.Header.RunId, step.VirtualNow, step.Batch, step.Skipped));
            }
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }
        catch (Exception ex)
        {
            stopped = true;
            logger.LogError(ex, "Run {RunId} playback failed", playback.Header.RunId);
        }
        finally
        {
            lock (_gate)
            {
                playback.Finished = true;
            }
        }

        await hub.Clients.All.RunFinished(new RunFinished(playback.Header.RunId, playback.Record.Metrics, stopped));
        logger.LogInformation("Run {RunId} finished (stopped: {Stopped})", playback.Header.RunId, stopped);
    }

    private sealed class Playback(RunHeader header, RunRecord record) : IDisposable
    {
        public RunHeader Header { get; } = header;

        public RunRecord Record { get; } = record;

        public CancellationTokenSource Cancellation { get; } = new();

        public int Sent { get; set; }

        public bool Finished { get; set; }

        // Cancel only: the playback task may still hold the token, and a source without timers needs no disposal.
        public void Dispose() => Cancellation.Cancel();
    }
}
