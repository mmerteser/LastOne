using System.Collections.Concurrent;
using System.Diagnostics;
using LastOne.Application;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Ports;
using LastOne.Application.Transport;
using LastOne.Domain;
using LastOne.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace LastOne.Api.Merkez;

public sealed record RealBurstRequest(int Level = 4, bool Duplicates = false);

/// <summary>What happened when real requests hit the real database at once.</summary>
public sealed record RealBurstResult(
    string Store,
    string Transport,
    int Level,
    int Orders,
    int Requests,
    int Stock,
    int ReservedInDatabase,
    int ConfirmedOrders,
    int Oversell,
    int DoubleTakes,
    int Conflicts,
    int DuplicatesSkipped,
    int LostEvents,
    int EventsDelivered,
    long ElapsedMs);

/// <summary>
/// Fires a hundred reservations at once through the real <see cref="OrderIntakeHandler"/>, database and
/// transport, then waits for the outbox to drain and the marketplaces to hear back. Unlike the simulation this is
/// not deterministic: thread timing decides who wins. What must hold anyway is checked by the integration tests.
/// </summary>
public sealed class RealBurst : IHostedService, IAsyncDisposable
{
    public const int Orders = 100;

    private readonly EfMerkezStore _store;
    private readonly IMessageTransport _transport;
    private readonly MerkezOptions _options;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentQueue<MerkezEvent> _received = new();
    private readonly List<IAsyncDisposable> _subscriptions = [];

    public RealBurst(EfMerkezStore store, IMessageTransport transport, IOptions<MerkezOptions> options)
    {
        _store = store;
        _transport = transport;
        _options = options.Value;
    }

    public bool IsBusy => _gate.CurrentCount == 0;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _store.ResetAsync(_options.InitialStock, cancellationToken);
        foreach (var marketplace in Enum.GetValues<MarketplaceId>())
        {
            _subscriptions.Add(await _transport.SubscribeAsync(
                Routing.SubscriberName(marketplace),
                (e, _) =>
                {
                    _received.Enqueue(e);
                    return Task.CompletedTask;
                },
                cancellationToken));
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task<RealBurstResult?> TryRunAsync(RealBurstRequest request, CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(0, cancellationToken))
        {
            return null;
        }

        try
        {
            return await RunAsync(request, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Registered both as a singleton and as a hosted service, so the container may call this twice.
        var subscriptions = _subscriptions.ToList();
        _subscriptions.Clear();
        foreach (var subscription in subscriptions)
        {
            await subscription.DisposeAsync();
        }
    }

    private async Task<RealBurstResult> RunAsync(RealBurstRequest request, CancellationToken cancellationToken)
    {
        await _store.ResetAsync(_options.InitialStock, cancellationToken);
        _received.Clear();
        var handler = new OrderIntakeHandler(_store, _transport, LayerSet.UpTo(request.Level), Guid.NewGuid);
        var messages = Enumerable.Range(1, Orders)
            .Select(i => new OrderMessage(Guid.NewGuid(), new OrderRef((MarketplaceId)(i % 3), i), OrderIntent.Reserve))
            .SelectMany(m => request.Duplicates ? [m, m] : new[] { m })
            .ToList();

        var clock = Stopwatch.StartNew();
        var results = await Task.WhenAll(messages.Select(m =>
            Task.Run(() => handler.HandleAsync(m, maxAttempts: 200, cancellationToken), cancellationToken)));
        await WaitForDeliveryAsync(cancellationToken);
        clock.Stop();

        var snapshot = await _store.SnapshotAsync(cancellationToken);
        var reservedOrders = results.Where(r => r.StockEvent is StockReserved).Select(r => r.StockEvent!.Order).ToList();
        var confirmed = _received
            .Where(e => e.Kind == MerkezEventKind.StockReserved)
            .Select(e => e.Order)
            .Distinct()
            .Count();
        return new RealBurstResult(
            _options.Store,
            _options.Transport,
            request.Level,
            Orders,
            messages.Count,
            _options.InitialStock,
            snapshot.Reserved,
            confirmed,
            Oversell: Math.Max(0, confirmed - _options.InitialStock),
            DoubleTakes: reservedOrders.Count - reservedOrders.Distinct().Count(),
            Conflicts: results.Sum(r => r.Conflicts),
            DuplicatesSkipped: results.Count(r => r.Status == IntakeStatus.Duplicate),
            LostEvents: results.Sum(r => r.LostEvents.Count),
            EventsDelivered: _received.Count,
            ElapsedMs: clock.ElapsedMilliseconds);
    }

    private async Task WaitForDeliveryAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        var lastCount = -1;
        while (DateTime.UtcNow < deadline)
        {
            var pending = (await _store.SnapshotAsync(cancellationToken)).PendingOutbox;
            if (pending == 0 && _received.Count == lastCount)
            {
                return;
            }

            lastCount = _received.Count;
            await Task.Delay(200, cancellationToken);
        }
    }
}
