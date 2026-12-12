namespace LastOne.Simulation.Scenario;

/// <summary>How hard each fault hits. Only the fault chosen in <see cref="ScenarioSettings.Fault"/> applies.</summary>
public sealed record FaultSettings
{
    public int BrokerDownAtMs { get; init; } = 60;

    public int BrokerDownForMs { get; init; } = 8_000;

    public double DuplicateChance { get; init; } = 0.35;

    public MsRange ExtraDelay { get; init; } = new(800, 2_500);

    /// <summary>Merkez crashes right after these commits (1-based count of commits in the run).</summary>
    public IReadOnlyList<int> CrashAfterCommits { get; init; } = [2, 6];

    public int RestartMs { get; init; } = 1_200;
}
