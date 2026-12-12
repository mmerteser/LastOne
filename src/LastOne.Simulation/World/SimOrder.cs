using LastOne.Domain;

namespace LastOne.Simulation.World;

public enum OrderState
{
    /// <summary>Layers 2+: waiting for Merkez's reservation.</summary>
    Pending,

    /// <summary>The customer was told "sold".</summary>
    Confirmed,

    /// <summary>Layers 2+: Merkez had no unit; the customer was told before paying.</summary>
    Rejected,

    /// <summary>The order was taken and then cancelled: the customer is affected.</summary>
    Cancelled,
}

/// <summary>An order as the marketplace that took it sees it.</summary>
internal sealed class SimOrder(OrderRef reference, long placedAt, OrderState state)
{
    public OrderRef Ref { get; } = reference;

    public long PlacedAt { get; } = placedAt;

    public OrderState State { get; set; } = state;

    /// <summary>The customer was told "sold" at some point, even if the order was cancelled later.</summary>
    public bool WasConfirmed { get; set; } = state == OrderState.Confirmed;

    /// <summary>When Merkez's answer arrived, or when the marketplace stopped waiting for it.</summary>
    public long? SettledAt { get; set; }

    /// <summary>The marketplace stopped waiting without hearing from Merkez.</summary>
    public bool TimedOut { get; set; }

    public bool IsSettled => SettledAt is not null;
}
