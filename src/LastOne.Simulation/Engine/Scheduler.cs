namespace LastOne.Simulation.Engine;

/// <summary>
/// A discrete-event scheduler on a virtual clock. Actions run one at a time, in order of time and then of
/// scheduling, so a run never depends on threads or wall-clock time: the same inputs give the same order.
/// </summary>
public sealed class Scheduler
{
    private readonly PriorityQueue<Action, (long At, long Sequence)> _queue = new();
    private long _sequence;
    private bool _stopped;

    /// <summary>Virtual time in milliseconds since the run started.</summary>
    public long Now { get; private set; }

    public void At(long time, Action action)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Now);
        _queue.Enqueue(action, (time, _sequence++));
    }

    public void After(long delay, Action action) => At(Now + delay, action);

    /// <summary>Runs until <see cref="Stop"/> is called, nothing is left, or the horizon is reached.</summary>
    public void Run(long horizon)
    {
        while (!_stopped && _queue.TryPeek(out _, out var key) && key.At <= horizon)
        {
            var action = _queue.Dequeue();
            Now = key.At;
            action();
        }
    }

    public void Stop() => _stopped = true;
}
