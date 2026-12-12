using LastOne.Application;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Outbox;
using LastOne.Domain;

namespace LastOne.Tests.Application;

public sealed class OrderIntakeHandlerTests
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly OrderRef Order = new(MarketplaceId.Bedesten, 9);

    private static OrderMessage Reserve() => new(Guid.NewGuid(), Order, OrderIntent.Reserve);

    private static (InMemoryMerkezStore Store, SwitchablePublisher Publisher, OrderIntakeHandler Handler) Build(int level)
    {
        var store = new InMemoryMerkezStore(StockItem.Create("SKU", 5));
        var publisher = new SwitchablePublisher();
        return (store, publisher, new OrderIntakeHandler(store, publisher, LayerSet.UpTo(level), Guid.NewGuid));
    }

    [Fact]
    public async Task Layer_2_commits_then_publishes_and_loses_the_event_if_the_broker_is_down()
    {
        var (store, publisher, handler) = Build(level: 2);
        publisher.IsDown = true;

        var result = await handler.HandleAsync(Reserve(), maxAttempts: 3, None);

        Assert.Equal(IntakeStatus.Committed, result.Status);
        Assert.Equal(1, store.Reserved); // the reservation is written...
        Assert.Equal(2, result.LostEvents.Count); // ...the verdict and the stock change are gone
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task Layer_3_keeps_the_events_in_the_outbox_until_the_broker_is_back()
    {
        var (store, publisher, handler) = Build(level: 3);
        var relay = new OutboxRelay(store, publisher);
        publisher.IsDown = true;

        var result = await handler.HandleAsync(Reserve(), maxAttempts: 3, None);
        var stalled = await relay.PublishPendingAsync(batchSize: 10, None);

        Assert.Empty(result.LostEvents);
        Assert.True(stalled.Stalled);
        Assert.Equal(2, store.PendingOutboxCount);

        publisher.IsDown = false;
        var pass = await relay.PublishPendingAsync(batchSize: 10, None);

        Assert.Equal(2, pass.Published);
        Assert.Equal(0, store.PendingOutboxCount);
        Assert.Equal(
            [MerkezEventKind.StockReserved, MerkezEventKind.StockChanged],
            publisher.Published.Select(e => e.Kind));
    }

    [Fact]
    public async Task Without_an_inbox_a_repeated_message_reserves_twice()
    {
        var (store, _, handler) = Build(level: 3);
        var message = Reserve();

        await handler.HandleAsync(message, maxAttempts: 3, None);
        await handler.HandleAsync(message, maxAttempts: 3, None);

        Assert.Equal(2, store.Reserved);
    }

    [Fact]
    public async Task With_an_inbox_a_repeated_message_is_recognized_and_ignored()
    {
        var (store, _, handler) = Build(level: 4);
        var message = Reserve();

        await handler.HandleAsync(message, maxAttempts: 3, None);
        var again = await handler.HandleAsync(message, maxAttempts: 3, None);

        Assert.Equal(IntakeStatus.Duplicate, again.Status);
        Assert.Equal(1, store.Reserved);
        Assert.Equal(2, store.PendingOutboxCount); // no second set of events either
    }

    [Fact]
    public async Task Two_copies_in_flight_together_are_caught_at_commit_by_the_inbox_key()
    {
        var (store, _, handler) = Build(level: 4);
        var message = Reserve();

        // Both copies pass the inbox check before either commits.
        var first = await handler.PrepareAsync(message, None);
        var second = await handler.PrepareAsync(message, None);

        Assert.Equal(CommitOutcome.Committed, await handler.CommitAsync(first, None));
        Assert.Equal(CommitOutcome.Duplicate, await handler.CommitAsync(second, None));
        Assert.Equal(1, store.Reserved);
    }

    [Fact]
    public async Task Layer_0_books_a_sale_and_says_so_when_there_is_nothing_left()
    {
        var store = new InMemoryMerkezStore(StockItem.Create("SKU", 1));
        var publisher = new SwitchablePublisher();
        var handler = new OrderIntakeHandler(store, publisher, LayerSet.UpTo(0), Guid.NewGuid);

        await handler.HandleAsync(new OrderMessage(Guid.NewGuid(), Order, OrderIntent.BookSale), 3, None);
        await handler.HandleAsync(new OrderMessage(Guid.NewGuid(), Order with { Number = 10 }, OrderIntent.BookSale), 3, None);

        // Layer 0 publishes verdicts only; stock changes reach marketplaces by polling.
        Assert.Equal(
            [MerkezEventKind.SaleBooked, MerkezEventKind.SaleUnfulfillable],
            publisher.Published.Select(e => e.Kind));
        Assert.Equal(0, store.OnHand);
    }
}
