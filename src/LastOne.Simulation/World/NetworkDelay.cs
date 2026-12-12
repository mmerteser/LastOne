using LastOne.Simulation.Engine;
using LastOne.Simulation.Scenario;

namespace LastOne.Simulation.World;

/// <summary>The delay fault: extra milliseconds on every network hop while it is active.</summary>
internal sealed class NetworkDelay(ScenarioSettings settings, SimRandom random)
{
    public int Extra() => settings.Fault == FaultKind.Delay ? settings.Faults.ExtraDelay.Draw(random) : 0;
}
