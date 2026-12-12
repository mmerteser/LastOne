using LastOne.Domain;

namespace LastOne.Application.Contracts;

/// <summary>What a marketplace asks of Merkez for an order.</summary>
public enum OrderIntent
{
    /// <summary>Layers 0–1: "I already sold this, book it."</summary>
    BookSale,

    /// <summary>Layers 2+: "set a unit aside before I confirm."</summary>
    Reserve,
}

/// <summary>
/// A marketplace's message to Merkez. Marketplaces deliver at least once (webhooks are retried), so the same
/// <see cref="MessageId"/> can arrive more than once.
/// </summary>
public sealed record OrderMessage(Guid MessageId, OrderRef Order, OrderIntent Intent);
