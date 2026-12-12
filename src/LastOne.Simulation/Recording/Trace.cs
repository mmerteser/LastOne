using LastOne.Simulation.Engine;

namespace LastOne.Simulation.Recording;

/// <summary>Collects the events of one run, stamped with the scheduler's virtual time.</summary>
public sealed class Trace(Scheduler scheduler)
{
    private readonly List<TraceEvent> _events = [];

    public IReadOnlyList<TraceEvent> Events => _events;

    public int Count(string kind) => _events.Count(e => e.K == kind);

    /// <summary>Records an event; <paramref name="shape"/> fills in its fields.</summary>
    public void Add(string kind, Func<TraceEvent, TraceEvent>? shape = null)
    {
        var traceEvent = new TraceEvent(scheduler.Now, kind);
        _events.Add(shape is null ? traceEvent : shape(traceEvent));
    }
}
