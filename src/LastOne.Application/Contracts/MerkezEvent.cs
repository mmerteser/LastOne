using LastOne.Domain;

namespace LastOne.Application.Contracts;

public enum MerkezEventKind
{
    SaleBooked,
    SaleUnfulfillable,
    StockReserved,
    ReservationRejected,
    StockChanged,
}

/// <summary>
/// An event Merkez publishes on the message bus. Every event carries the stock level and version, so a
/// marketplace can keep its displayed stock in step and ignore pictures older than the one it has.
/// </summary>
public sealed record MerkezEvent(Guid EventId, MerkezEventKind Kind, OrderRef? Order, int Available, int Version)
{
    /// <summary>The marketplace an order verdict is for; <c>null</c> for broadcasts to every marketplace.</summary>
    public MarketplaceId? Recipient => Kind == MerkezEventKind.StockChanged ? null : Order?.Marketplace;

    public static MerkezEvent Verdict(Guid eventId, StockEvent stockEvent) => new(
        eventId,
        stockEvent switch
        {
            SaleBooked => MerkezEventKind.SaleBooked,
            SaleUnfulfillable => MerkezEventKind.SaleUnfulfillable,
            StockReserved => MerkezEventKind.StockReserved,
            ReservationRejected => MerkezEventKind.ReservationRejected,
            _ => throw new ArgumentOutOfRangeException(nameof(stockEvent), stockEvent, "Unknown stock event."),
        },
        stockEvent.Order,
        stockEvent.Available,
        stockEvent.Version);

    public static MerkezEvent StockChanged(Guid eventId, int available, int version) =>
        new(eventId, MerkezEventKind.StockChanged, Order: null, available, version);
}
