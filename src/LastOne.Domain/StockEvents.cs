namespace LastOne.Domain;

/// <summary>
/// Something that happened to the stock record. Every event carries the stock level and version right after
/// it happened, so a listener can tell an old picture from a new one.
/// </summary>
public abstract record StockEvent(OrderRef Order, int Available, int Version)
{
    /// <summary>True when the event changed the quantity (and therefore the version).</summary>
    public abstract bool ChangedStock { get; }
}

/// <summary>Layer 0–1: a sale the marketplace had already made was booked against real stock.</summary>
public sealed record SaleBooked(OrderRef Order, int Available, int Version) : StockEvent(Order, Available, Version)
{
    public override bool ChangedStock => true;
}

/// <summary>Layer 0–1: the marketplace sold a unit that does not exist. The order has to be cancelled.</summary>
public sealed record SaleUnfulfillable(OrderRef Order, int Available, int Version) : StockEvent(Order, Available, Version)
{
    public override bool ChangedStock => false;
}

/// <summary>Layer 2+: a unit was set aside for the order before the marketplace confirmed it.</summary>
public sealed record StockReserved(OrderRef Order, int Available, int Version) : StockEvent(Order, Available, Version)
{
    public override bool ChangedStock => true;
}

/// <summary>Layer 2+: no unit left, so the marketplace must not confirm the order.</summary>
public sealed record ReservationRejected(OrderRef Order, int Available, int Version) : StockEvent(Order, Available, Version)
{
    public override bool ChangedStock => false;
}
