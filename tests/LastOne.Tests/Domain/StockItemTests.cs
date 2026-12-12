using LastOne.Domain;

namespace LastOne.Tests.Domain;

public sealed class StockItemTests
{
    private static readonly OrderRef Order = new(MarketplaceId.Carsi, 1);

    [Fact]
    public void Reserve_sets_a_unit_aside_and_bumps_the_version()
    {
        var stock = StockItem.Create("SKU", onHand: 2);

        var result = stock.Reserve(Order);

        var reserved = Assert.IsType<StockReserved>(result);
        Assert.Equal(1, stock.Available);
        Assert.Equal(1, stock.Reserved);
        Assert.Equal(2, stock.OnHand);
        Assert.Equal(1, stock.Version);
        Assert.Equal(new StockReserved(Order, Available: 1, Version: 1), reserved);
        Assert.True(stock.HasChanges);
    }

    [Fact]
    public void Reserve_without_stock_is_rejected_and_changes_nothing()
    {
        var stock = StockItem.Rehydrate("SKU", onHand: 1, reserved: 1, version: 7);

        var result = stock.Reserve(Order);

        Assert.IsType<ReservationRejected>(result);
        Assert.Equal(0, stock.Available);
        Assert.Equal(7, stock.Version);
        Assert.False(stock.HasChanges);
    }

    [Fact]
    public void BookSale_takes_a_unit_off_hand()
    {
        var stock = StockItem.Create("SKU", onHand: 1);

        Assert.IsType<SaleBooked>(stock.BookSale(Order));
        Assert.Equal(0, stock.OnHand);

        Assert.IsType<SaleUnfulfillable>(stock.BookSale(Order with { Number = 2 }));
        Assert.Equal(2, stock.Events.Count);
    }

    [Fact]
    public void Rehydrate_rejects_impossible_rows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StockItem.Rehydrate("SKU", onHand: 1, reserved: 2, version: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StockItem.Create("SKU", onHand: -1));
    }

    [Theory]
    [InlineData(0, 5, 5)]
    [InlineData(2, 5, 3)]
    [InlineData(2, 1, 0)]
    public void SafetyStock_hides_units_but_never_shows_less_than_zero(int units, int available, int shown) =>
        Assert.Equal(shown, new SafetyStock(units).Shown(available));
}
