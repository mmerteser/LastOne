namespace LastOne.Simulation.Scenario;

/// <summary>An inclusive range of milliseconds that a latency is drawn from.</summary>
public readonly record struct MsRange(int Min, int Max)
{
    public int Draw(Engine.SimRandom random) => random.Between(Min, Max);
}
