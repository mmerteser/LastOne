using LastOne.Simulation.Recording;

namespace LastOne.Api.Runs;

/// <summary>One step of a paced stream: wait, then send a batch (and say if a quiet stretch was skipped).</summary>
public sealed record PacedStep(int DelayMs, long VirtualNow, IReadOnlyList<TraceEvent> Batch, SkippedSpan? Skipped);

public sealed record SkippedSpan(long FromMs, long ToMs);

/// <summary>
/// Turns a recording into a stream that plays at a chosen speed. Quiet stretches (a broker outage, a timeout
/// wait) are jumped over so nobody watches nothing for half a minute; every jump is announced. The static
/// replay in the interface uses the same rules (web/src/app/player/pacer.ts).
/// </summary>
public static class Pacer
{
    public const int TickMs = 50;
    public const int QuietThresholdMs = 1_500;
    public const int LeadInMs = 300;

    /// <param name="speed">Virtual milliseconds per real millisecond; 1 is real time.</param>
    public static IEnumerable<PacedStep> Plan(IReadOnlyList<TraceEvent> events, double speed)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(speed);
        var index = 0;
        var virtualNow = 0L;
        while (index < events.Count)
        {
            virtualNow += (long)Math.Max(1, Math.Round(TickMs * speed));
            SkippedSpan? skipped = null;
            var next = events[index].T;
            if (next - virtualNow > QuietThresholdMs)
            {
                skipped = new SkippedSpan(virtualNow, next - LeadInMs);
                virtualNow = next - LeadInMs;
            }

            var start = index;
            while (index < events.Count && events[index].T <= virtualNow)
            {
                index++;
            }

            yield return new PacedStep(TickMs, virtualNow, events.Skip(start).Take(index - start).ToList(), skipped);
        }
    }
}
