using LastOne.Application;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Transport;
using LastOne.Domain;

namespace LastOne.IntegrationTests;

/// <summary>
/// The simulation schedules concurrency; here it is real: many requests on many threads against a real
/// database, through the same <see cref="OrderIntakeHandler"/>.
/// </summary>
public sealed class ConcurrencyTests
{
    private const int Stock = 5;
    private const int Orders = 100;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Providers => new("sqlite", "postgres");

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task A_hundred_simultaneous_reservations_never_promise_more_than_exists(string provider)
    {
        var (store, _) = await Infra.FreshStoreAsync(provider, Stock);
        var handler = new OrderIntakeHandler(store, new InMemoryTransport(), LayerSet.UpTo(4), Guid.NewGuid);
        var messages = Enumerable.Range(1, Orders)
            .Select(i => new OrderMessage(Guid.NewGuid(), new OrderRef((MarketplaceId)(i % 3), i), OrderIntent.Reserve));

        var results = await Task.WhenAll(messages.Select(m => Task.Run(() => handler.HandleAsync(m, maxAttempts: 200, Ct), Ct)));

        Assert.All(results, r => Assert.Equal(IntakeStatus.Committed, r.Status));
        Assert.Equal(Stock, results.Count(r => r.StockEvent is StockReserved));
        Assert.Equal(Orders - Stock, results.Count(r => r.StockEvent is ReservationRejected));
        var snapshot = await store.SnapshotAsync(Ct);
        Assert.Equal((Stock, Stock), (snapshot.Reserved, snapshot.Version));
        Assert.Equal(Orders * 1 + Stock, snapshot.PendingOutbox); // one verdict each, plus a stock change per reservation
        TestContext.Current.SendDiagnosticMessage($"{provider}: {results.Sum(r => r.Conflicts)} conflicts retried");
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Copies_of_the_same_message_arriving_together_take_one_unit(string provider)
    {
        var (store, _) = await Infra.FreshStoreAsync(provider, Stock);
        var handler = new OrderIntakeHandler(store, new InMemoryTransport(), LayerSet.UpTo(4), Guid.NewGuid);
        var messages = Enumerable.Range(1, 3)
            .Select(i => new OrderMessage(Guid.NewGuid(), new OrderRef(MarketplaceId.Carsi, i), OrderIntent.Reserve))
            .ToList();

        // Every message four times, all at once.
        var results = await Task.WhenAll(messages.SelectMany(m => Enumerable.Repeat(m, 4))
            .Select(m => Task.Run(() => handler.HandleAsync(m, maxAttempts: 200, Ct), Ct)));

        Assert.Equal(3, results.Count(r => r.Status == IntakeStatus.Committed));
        Assert.Equal(9, results.Count(r => r.Status == IntakeStatus.Duplicate));
        var snapshot = await store.SnapshotAsync(Ct);
        Assert.Equal((3, 3), (snapshot.Reserved, snapshot.Inbox));
    }
}
