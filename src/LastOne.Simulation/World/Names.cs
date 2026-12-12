using LastOne.Application.Contracts;
using LastOne.Domain;

namespace LastOne.Simulation.World;

/// <summary>The identifiers a recording uses for marketplaces and message kinds.</summary>
public static class Names
{
    public static string Of(MarketplaceId marketplace) => marketplace switch
    {
        MarketplaceId.Carsi => "carsi",
        MarketplaceId.Bedesten => "bedesten",
        MarketplaceId.Pasaj => "pasaj",
        _ => throw new ArgumentOutOfRangeException(nameof(marketplace), marketplace, null),
    };

    public static string Of(OrderIntent intent) => intent switch
    {
        OrderIntent.BookSale => "bookSale",
        OrderIntent.Reserve => "reserve",
        _ => throw new ArgumentOutOfRangeException(nameof(intent), intent, null),
    };

    public static string Of(MerkezEventKind kind) => kind switch
    {
        MerkezEventKind.SaleBooked => "saleBooked",
        MerkezEventKind.SaleUnfulfillable => "saleUnfulfillable",
        MerkezEventKind.StockReserved => "stockReserved",
        MerkezEventKind.ReservationRejected => "reservationRejected",
        MerkezEventKind.StockChanged => "stockChanged",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
