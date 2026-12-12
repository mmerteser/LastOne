using LastOne.Application.Ports;

namespace LastOne.Application.Outbox;

/// <summary>
/// Moves committed outbox entries to the broker, oldest first. If the broker refuses, the relay stops and the
/// entries stay in the table for the next pass; nothing is lost, only delayed.
/// </summary>
/// <remarks>
/// An entry is marked published only after the broker accepted it. A crash between the two steps publishes
/// the entry again on the next pass, so delivery is at least once and consumers must tolerate repeats.
/// </remarks>
public sealed class OutboxRelay(IOutboxStore store, IEventPublisher publisher)
{
    public async ValueTask<RelayPass> PublishPendingAsync(int batchSize, CancellationToken cancellationToken)
    {
        var pending = await store.GetPendingAsync(batchSize, cancellationToken);
        var published = 0;
        foreach (var entry in pending)
        {
            try
            {
                await publisher.PublishAsync(entry.Event, cancellationToken);
            }
            catch (TransportUnavailableException)
            {
                return new RelayPass(published, Stalled: true);
            }

            await store.MarkPublishedAsync(entry.Id, cancellationToken);
            published++;
        }

        return new RelayPass(published, Stalled: false);
    }
}

public sealed record RelayPass(int Published, bool Stalled);
