using LastOne.Application.Contracts;
using LastOne.Domain;

namespace LastOne.Application.Ports;

/// <summary>
/// Merkez's database as the intake sees it. <see cref="CommitAsync"/> is one transaction: the stock row, the
/// outbox rows and the inbox row are written together or not at all.
/// </summary>
public interface IMerkezStore
{
    ValueTask<bool> WasProcessedAsync(Guid messageId, CancellationToken cancellationToken);

    ValueTask<StockItem> LoadStockAsync(CancellationToken cancellationToken);

    /// <exception cref="ConcurrencyConflictException">The stock row changed since it was loaded.</exception>
    /// <exception cref="DuplicateMessageException">The inbox already holds the message id.</exception>
    ValueTask CommitAsync(IntakeCommit commit, CancellationToken cancellationToken);
}

/// <param name="Stock">The loaded aggregate; written only if it has changes.</param>
/// <param name="OutboxEvents">Events to store for later publishing (empty when the outbox is off).</param>
/// <param name="InboxMessageId">Message id to remember (null when the inbox is off).</param>
public sealed record IntakeCommit(StockItem Stock, IReadOnlyList<MerkezEvent> OutboxEvents, Guid? InboxMessageId);

public sealed class ConcurrencyConflictException(int expectedVersion)
    : Exception($"Stock row is no longer at version {expectedVersion}.")
{
    public int ExpectedVersion { get; } = expectedVersion;
}

public sealed class DuplicateMessageException(Guid messageId)
    : Exception($"Message {messageId} was already processed.")
{
    public Guid MessageId { get; } = messageId;
}
