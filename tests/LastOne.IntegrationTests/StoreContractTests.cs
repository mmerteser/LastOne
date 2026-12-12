using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Domain;

namespace LastOne.IntegrationTests;

/// <summary>The SQL store keeps the same promises as the in-memory one the simulation uses (ADR 0004).</summary>
public sealed class StoreContractTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Providers => new("sqlite", "postgres");

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task A_writer_with_a_stale_version_is_refused(string provider)
    {
        var (store, _) = await Infra.FreshStoreAsync(provider, onHand: 3);
        var first = await store.LoadStockAsync(Ct);
        var second = await store.LoadStockAsync(Ct);
        first.Reserve(new OrderRef(MarketplaceId.Carsi, 1));
        second.Reserve(new OrderRef(MarketplaceId.Pasaj, 2));

        await store.CommitAsync(new IntakeCommit(first, [], null), Ct);
        await Assert.ThrowsAsync<ConcurrencyConflictException>(
            () => store.CommitAsync(new IntakeCommit(second, [], null), Ct).AsTask());

        var snapshot = await store.SnapshotAsync(Ct);
        Assert.Equal((3, 1, 1), (snapshot.OnHand, snapshot.Reserved, snapshot.Version));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task A_repeated_message_rolls_back_the_whole_transaction(string provider)
    {
        var (store, _) = await Infra.FreshStoreAsync(provider, onHand: 3);
        var messageId = Guid.NewGuid();
        var first = await store.LoadStockAsync(Ct);
        var verdict = MerkezEvent.Verdict(Guid.NewGuid(), first.Reserve(new OrderRef(MarketplaceId.Carsi, 1)));
        await store.CommitAsync(new IntakeCommit(first, [verdict], messageId), Ct);

        var again = await store.LoadStockAsync(Ct);
        var second = MerkezEvent.Verdict(Guid.NewGuid(), again.Reserve(new OrderRef(MarketplaceId.Carsi, 1)));
        await Assert.ThrowsAsync<DuplicateMessageException>(
            () => store.CommitAsync(new IntakeCommit(again, [second], messageId), Ct).AsTask());

        // Neither the stock update nor the outbox row of the repeat survived.
        var snapshot = await store.SnapshotAsync(Ct);
        Assert.Equal((1, 1, 1), (snapshot.Reserved, snapshot.PendingOutbox, snapshot.Inbox));
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Outbox_entries_come_back_oldest_first_until_marked(string provider)
    {
        var (store, _) = await Infra.FreshStoreAsync(provider, onHand: 3);
        var events = new List<MerkezEvent>();
        for (var i = 1; i <= 3; i++)
        {
            var stock = await store.LoadStockAsync(Ct);
            var e = MerkezEvent.Verdict(Guid.NewGuid(), stock.Reserve(new OrderRef(MarketplaceId.Bedesten, i)));
            events.Add(e);
            await store.CommitAsync(new IntakeCommit(stock, [e], null), Ct);
        }

        var pending = await store.GetPendingAsync(10, Ct);
        Assert.Equal(events, pending.Select(p => p.Event));

        await store.MarkPublishedAsync(pending[0].Id, Ct);
        Assert.Equal(events.Skip(1), (await store.GetPendingAsync(10, Ct)).Select(p => p.Event));
    }
}
