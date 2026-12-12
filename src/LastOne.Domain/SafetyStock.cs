namespace LastOne.Domain;

/// <summary>
/// The business-side shortcut: tell the marketplaces a few units less than Merkez really has. It narrows the
/// oversell window, and it also leaves units unsold.
/// </summary>
public readonly record struct SafetyStock
{
    public SafetyStock(int units)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(units);
        Units = units;
    }

    public static SafetyStock None => default;

    public int Units { get; }

    /// <summary>The quantity a marketplace is allowed to show for a given real available quantity.</summary>
    public int Shown(int available) => Math.Max(0, available - Units);
}
