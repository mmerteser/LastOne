using LastOne.Application.Contracts;

namespace LastOne.Application.Ports;

/// <summary>The outbox table: events committed with the stock change, waiting to be published.</summary>
public interface IOutboxStore
{
    /// <summary>Unpublished entries, oldest first.</summary>
    ValueTask<IReadOnlyList<OutboxEntry>> GetPendingAsync(int maxCount, CancellationToken cancellationToken);

    ValueTask MarkPublishedAsync(long entryId, CancellationToken cancellationToken);
}

public sealed record OutboxEntry(long Id, MerkezEvent Event);
