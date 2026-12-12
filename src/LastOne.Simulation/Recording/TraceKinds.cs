namespace LastOne.Simulation.Recording;

/// <summary>
/// Every kind of event a run records. The list is the vocabulary of the recording format
/// (docs/kayit-semasi.md); the interface renders each kind.
/// </summary>
public static class TraceKinds
{
    public const string CustomerTurnedAway = "order.turnedAway";
    public const string OrderPlaced = "order.placed";
    public const string OrderConfirmed = "order.confirmed";
    public const string OrderRejected = "order.rejected";
    public const string OrderCancelled = "order.cancelled";
    public const string OrderUnanswered = "order.unanswered";

    public const string HttpSent = "http.sent";
    public const string HttpReceived = "http.received";
    public const string HttpRefused = "http.refused";
    public const string HttpTimeout = "http.timeout";

    public const string MerkezCommitted = "merkez.committed";
    public const string MerkezConflict = "merkez.conflict";
    public const string MerkezDuplicate = "merkez.duplicate";
    public const string MerkezCrashed = "merkez.crashed";
    public const string MerkezRestarted = "merkez.restarted";
    public const string OutboxStored = "outbox.stored";

    public const string BusPublished = "bus.published";
    public const string BusLost = "bus.lost";
    public const string BusDelivered = "bus.delivered";
    public const string BrokerDown = "broker.down";
    public const string BrokerUp = "broker.up";

    public const string MarketplaceStock = "mp.stock";
}
