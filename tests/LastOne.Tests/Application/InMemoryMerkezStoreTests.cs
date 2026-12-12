using LastOne.Application;
using LastOne.Application.Ports;
using LastOne.Domain;

namespace LastOne.Tests.Application;

public sealed class InMemoryMerkezStoreTests
{
    private static readonly CancellationToken None = CancellationToken.None;

    [Fact]
    public async Task Two_writers_from_the_same_version_cannot_both_win()
    {
        var store = new InMemoryMerkezStore(StockItem.Create("SKU", 1));
        var first = await store.LoadStockAsync(None);
        var second = await store.LoadStockAsync(None);
        first.Reserve(new OrderRef(MarketplaceId.Carsi, 1));
        second.Reserve(new OrderRef(MarketplaceId.Pasaj, 2));

        await store.CommitAsync(new IntakeCommit(first, [], null), None);
        var conflict = await Assert.ThrowsAsync<ConcurrencyConflictException>(
            () => store.CommitAsync(new IntakeCommit(second, [], null), None).AsTask());

        Assert.Equal(0, conflict.ExpectedVersion);
        Assert.Equal(1, store.Reserved);
    }

    [Fact]
    public async Task Without_the_version_check_the_second_writer_overwrites_the_first()
    {
        var store = new InMemoryMerkezStore(StockItem.Create("SKU", 1), checkVersion: false);
        var first = await store.LoadStockAsync(None);
        var second = await store.LoadStockAsync(None);
        Assert.IsType<StockReserved>(first.Reserve(new OrderRef(MarketplaceId.Carsi, 1)));
        Assert.IsType<StockReserved>(second.Reserve(new OrderRef(MarketplaceId.Pasaj, 2)));

        await store.CommitAsync(new IntakeCommit(first, [], null), None);
        await store.CommitAsync(new IntakeCommit(second, [], null), None);

        // Two customers were promised the one unit; the row shows a single reservation. A lost update.
        Assert.Equal(1, store.Reserved);
    }

    [Fact]
    public async Task The_inbox_refuses_a_message_id_it_already_holds()
    {
        var store = new InMemoryMerkezStore(StockItem.Create("SKU", 5));
        var id = Guid.NewGuid();
        var first = await store.LoadStockAsync(None);
        first.Reserve(new OrderRef(MarketplaceId.Carsi, 1));
        await store.CommitAsync(new IntakeCommit(first, [], id), None);

        var again = await store.LoadStockAsync(None);
        again.Reserve(new OrderRef(MarketplaceId.Carsi, 1));
        await Assert.ThrowsAsync<DuplicateMessageException>(
            () => store.CommitAsync(new IntakeCommit(again, [], id), None).AsTask());

        Assert.Equal(1, store.Reserved);
        Assert.True(await store.WasProcessedAsync(id, None));
    }
}
