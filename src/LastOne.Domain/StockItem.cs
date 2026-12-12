namespace LastOne.Domain;

/// <summary>
/// The stock record Merkez keeps for one product: the aggregate root for everything that changes the sellable
/// quantity. Each change bumps <see cref="Version"/>; stores use it as the optimistic concurrency token, so two
/// writers that read the same version cannot both win.
/// </summary>
/// <remarks>Every order in this lab is for exactly one unit, which keeps the rules easy to follow.</remarks>
public sealed class StockItem
{
    private readonly List<StockEvent> _events = [];

    private StockItem(string sku, int onHand, int reserved, int version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentOutOfRangeException.ThrowIfNegative(onHand);
        ArgumentOutOfRangeException.ThrowIfNegative(reserved);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reserved, onHand);
        ArgumentOutOfRangeException.ThrowIfNegative(version);

        Sku = sku;
        OnHand = onHand;
        Reserved = reserved;
        Version = version;
        OriginalVersion = version;
    }

    public string Sku { get; }

    /// <summary>Units physically in the warehouse.</summary>
    public int OnHand { get; private set; }

    /// <summary>Units promised to orders that are not shipped yet.</summary>
    public int Reserved { get; private set; }

    /// <summary>Units that can still be promised to a customer.</summary>
    public int Available => OnHand - Reserved;

    public int Version { get; private set; }

    /// <summary>The version this instance was loaded with; a store writes only if the row still has it.</summary>
    public int OriginalVersion { get; }

    public bool HasChanges => Version != OriginalVersion;

    public IReadOnlyList<StockEvent> Events => _events;

    public static StockItem Create(string sku, int onHand) => new(sku, onHand, reserved: 0, version: 0);

    public static StockItem Rehydrate(string sku, int onHand, int reserved, int version) =>
        new(sku, onHand, reserved, version);

    /// <summary>
    /// Layers 0–1: the marketplace has already told its customer "sold". Merkez can only book the sale or admit
    /// that there is nothing to ship.
    /// </summary>
    public StockEvent BookSale(OrderRef order)
    {
        if (Available < 1)
        {
            return Raise(new SaleUnfulfillable(order, Available, Version));
        }

        OnHand -= 1;
        Version += 1;
        return Raise(new SaleBooked(order, Available, Version));
    }

    /// <summary>Layers 2+: the marketplace asks first and confirms only if a unit was set aside.</summary>
    public StockEvent Reserve(OrderRef order)
    {
        if (Available < 1)
        {
            return Raise(new ReservationRejected(order, Available, Version));
        }

        Reserved += 1;
        Version += 1;
        return Raise(new StockReserved(order, Available, Version));
    }

    private StockEvent Raise(StockEvent stockEvent)
    {
        _events.Add(stockEvent);
        return stockEvent;
    }
}
