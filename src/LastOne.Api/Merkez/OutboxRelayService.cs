using LastOne.Application.Outbox;

namespace LastOne.Api.Merkez;

/// <summary>Runs the outbox relay on a short timer. One instance per database (see ADR 0003).</summary>
public sealed class OutboxRelayService(OutboxRelay relay, ILogger<OutboxRelayService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        var stalled = false;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var pass = await relay.PublishPendingAsync(batchSize: 200, stoppingToken);
                if (pass.Stalled != stalled)
                {
                    stalled = pass.Stalled;
                    logger.LogWarning("Outbox relay {State}", stalled ? "stalled: broker unavailable" : "resumed");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox relay pass failed");
            }
        }
    }
}
