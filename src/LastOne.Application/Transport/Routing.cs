using LastOne.Application.Contracts;
using LastOne.Domain;

namespace LastOne.Application.Transport;

/// <summary>Who gets an event: the marketplace a verdict is for, or everyone for a stock change.</summary>
public static class Routing
{
    public static string SubscriberName(MarketplaceId marketplace) => marketplace.ToString().ToLowerInvariant();

    public static bool IsFor(MerkezEvent message, string subscriber) =>
        message.Recipient is not { } recipient || SubscriberName(recipient) == subscriber;
}
