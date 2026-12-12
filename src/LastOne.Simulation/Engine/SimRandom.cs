namespace LastOne.Simulation.Engine;

/// <summary>
/// A small seeded generator (SplitMix64). It is written out here instead of using <see cref="Random"/> so the
/// sequence is fixed by this file alone, whatever the runtime version.
/// </summary>
/// <remarks>
/// Each concern gets its own named stream (<see cref="Stream"/>). Switching a layer on adds messages and so
/// draws more latencies, but it does not move the customers: they come from their own stream, and every layer
/// faces the same arrivals.
/// </remarks>
public sealed class SimRandom
{
    private ulong _state;

    private SimRandom(ulong state) => _state = state;

    public static SimRandom Stream(int seed, string name)
    {
        var hash = 14695981039346656037UL; // FNV-1a over the stream name
        foreach (var c in name)
        {
            hash = (hash ^ c) * 1099511628211UL;
        }

        return new SimRandom(hash ^ ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL));
    }

    public ulong NextUInt64()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>A uniform integer in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public int Between(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        return min + (int)(NextUInt64() % (ulong)(max - min + 1));
    }

    /// <summary>A uniform number in [0, 1).</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    public bool Chance(double probability) => NextDouble() < probability;
}
