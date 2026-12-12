namespace LastOne.Infrastructure.Persistence;

/// <summary>The stock table. <see cref="Version"/> is the optimistic concurrency token (ADR 0004).</summary>
public sealed class StockRow
{
    public required string Sku { get; set; }

    public int OnHand { get; set; }

    public int Reserved { get; set; }

    public int Version { get; set; }
}

/// <summary>An event written in the same transaction as the stock change, waiting for the relay.</summary>
public sealed class OutboxRow
{
    public long Id { get; set; }

    public Guid EventId { get; set; }

    public required string Kind { get; set; }

    public required string Payload { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }
}

/// <summary>A processed message id. The primary key is what stops a second copy.</summary>
public sealed class InboxRow
{
    public Guid MessageId { get; set; }

    public DateTimeOffset ProcessedAt { get; set; }
}
