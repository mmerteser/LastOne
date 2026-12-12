using LastOne.Application;
using LastOne.Simulation.Scenario;

namespace LastOne.Api.Runs;

/// <summary>What the interface sends to start a live run.</summary>
public sealed record RunRequest(
    int Level,
    int SafetyStock = 0,
    FaultKind Fault = FaultKind.None,
    int Seed = 42,
    double Speed = 0.25)
{
    public const double MinSpeed = 0.05;
    public const double MaxSpeed = 64;
    public const int MaxSafetyStock = 3;

    public IReadOnlyList<string> Validate()
    {
        List<string> errors = [];
        if (Level is < 0 or > LayerSet.MaxLevel)
        {
            errors.Add($"level must be between 0 and {LayerSet.MaxLevel}");
        }

        if (SafetyStock is < 0 or > MaxSafetyStock)
        {
            errors.Add($"safetyStock must be between 0 and {MaxSafetyStock}");
        }

        if (!Enum.IsDefined(Fault))
        {
            errors.Add("fault is not known");
        }

        if (Seed is < 1 or > 1_000_000)
        {
            errors.Add("seed must be between 1 and 1000000");
        }

        if (Speed is < MinSpeed or > MaxSpeed || double.IsNaN(Speed))
        {
            errors.Add($"speed must be between {MinSpeed} and {MaxSpeed}");
        }

        return errors;
    }

    public ScenarioSettings ToSettings() => new()
    {
        Seed = Seed,
        Layers = LayerSet.UpTo(Level),
        SafetyStock = SafetyStock,
        Fault = Fault,
    };
}
