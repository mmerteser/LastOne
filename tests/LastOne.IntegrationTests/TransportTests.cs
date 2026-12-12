using System.Collections.Concurrent;
using LastOne.Application;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Outbox;
using LastOne.Application.Ports;
using LastOne.Application.Transport;
using LastOne.Domain;
using LastOne.Infrastructure.Messaging;

namespace LastOne.IntegrationTests;

/// <summary>Both transports keep the same promises: routing, and redelivery when a handler fails.</summary>
public sealed class TransportTests
{
    private static readonly string[] Subscribers = ["carsi", "bedesten", "pasaj"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Transports => new("memory", "rabbitmq");

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task Verdicts_reach_their_marketplace_and_stock_changes_reach_all(string kind)
    {
        await using var transport = await CreateAsync(kind);
        var received = new ConcurrentDictionary<string, ConcurrentBag<MerkezEventKind>>();
        var subscriptions = new List<IAsyncDisposable>();
        foreach (var name in Subscribers)
        {
            var bag = received.GetOrAdd(name, _ => []);
            subscriptions.Add(await transport.Transport.SubscribeAsync(name, (e, _) => { bag.Add(e.Kind); return Task.CompletedTask; }, Ct));
        }

        await transport.Transport.PublishAsync(
            new MerkezEvent(Guid.NewGuid(), MerkezEventKind.StockReserved, new OrderRef(MarketplaceId.Bedesten, 1), 4, 1), Ct);
        await transport.Transport.PublishAsync(MerkezEvent.StockChanged(Guid.NewGuid(), 4, 1), Ct);

        await Eventually(() => received.Values.Sum(b => b.Count) == 4);
        Assert.Equal([MerkezEventKind.StockChanged], received["carsi"]);
        Assert.Equal([MerkezEventKind.StockChanged], received["pasaj"]);
        Assert.Equal(2, received["bedesten"].Count);
        foreach (var s in subscriptions)
        {
            await s.DisposeAsync();
        }
    }

    [Theory]
    [MemberData(nameof(Transports))]
    public async Task A_message_whose_handler_fails_is_delivered_again(string kind)
    {
        await using var transport = await CreateAsync(kind);
        var attempts = 0;
        await using var subscription = await transport.Transport.SubscribeAsync(
            "pasaj",
            (_, _) => Interlocked.Increment(ref attempts) == 1 ? throw new InvalidOperationException("crash") : Task.CompletedTask,
            Ct);

        await transport.Transport.PublishAsync(MerkezEvent.StockChanged(Guid.NewGuid(), 1, 9), Ct);

        await Eventually(() => Volatile.Read(ref attempts) >= 2);
    }

    [Fact]
    public async Task An_unreachable_broker_is_reported_as_unavailable()
    {
        await using var transport = new RabbitMqTransport(new Uri("amqp://guest:guest@127.0.0.1:1/"));

        await Assert.ThrowsAsync<TransportUnavailableException>(
            () => transport.PublishAsync(MerkezEvent.StockChanged(Guid.NewGuid(), 1, 1), Ct).AsTask());
    }

    [Fact]
    public async Task Outbox_on_postgres_reaches_rabbitmq_after_the_broker_was_unreachable()
    {
        Infra.Need(Infra.RabbitMq, "LASTONE_RABBITMQ");
        var (store, _) = await Infra.FreshStoreAsync("postgres", onHand: 2);
        await using var broken = new RabbitMqTransport(new Uri("amqp://guest:guest@127.0.0.1:1/"));
        await using var rabbit = await CreateAsync("rabbitmq");
        var delivered = new ConcurrentBag<MerkezEvent>();
        await using var subscription = await rabbit.Transport.SubscribeAsync("carsi", (e, _) => { delivered.Add(e); return Task.CompletedTask; }, Ct);

        // Merkez commits with the broker unreachable: nothing is lost, the events wait in the outbox.
        var handler = new OrderIntakeHandler(store, broken, LayerSet.UpTo(4), Guid.NewGuid);
        var result = await handler.HandleAsync(
            new OrderMessage(Guid.NewGuid(), new OrderRef(MarketplaceId.Carsi, 1), OrderIntent.Reserve), 5, Ct);
        var stalled = await new OutboxRelay(store, broken).PublishPendingAsync(10, Ct);

        Assert.Equal(IntakeStatus.Committed, result.Status);
        Assert.True(stalled.Stalled);
        Assert.Equal(2, (await store.SnapshotAsync(Ct)).PendingOutbox);

        var pass = await new OutboxRelay(store, rabbit.Transport).PublishPendingAsync(10, Ct);

        Assert.Equal(2, pass.Published);
        await Eventually(() => delivered.Count == 2);
        Assert.Contains(delivered, e => e.Kind == MerkezEventKind.StockReserved && e.Order == new OrderRef(MarketplaceId.Carsi, 1));
        Assert.Contains(delivered, e => e.Kind == MerkezEventKind.StockChanged && e.Available == 1);
        Assert.Equal(0, (await store.SnapshotAsync(Ct)).PendingOutbox);
    }

    private static async Task<TransportUnderTest> CreateAsync(string kind)
    {
        if (kind == "memory")
        {
            return new TransportUnderTest(new InMemoryTransport(), null);
        }

        Infra.Need(Infra.RabbitMq, "LASTONE_RABBITMQ");
        var exchange = $"lastone.test.{Guid.NewGuid():N}";
        var rabbit = new RabbitMqTransport(Infra.RabbitMq!, exchange);
        foreach (var name in Subscribers)
        {
            await rabbit.PurgeAsync(name, Ct);
        }

        return new TransportUnderTest(rabbit, rabbit);
    }

    private static async Task Eventually(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for delivery.");
            await Task.Delay(20, Ct);
        }
    }

    private sealed record TransportUnderTest(IMessageTransport Transport, IAsyncDisposable? Owned) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Owned?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
