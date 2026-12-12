namespace LastOne.Simulation.Recording;

/// <summary>What a run measured. All times are virtual milliseconds.</summary>
/// <param name="Customers">Customers who tried to buy.</param>
/// <param name="TurnedAway">Customers who saw zero stock and left.</param>
/// <param name="Placed">Orders taken by a marketplace.</param>
/// <param name="Confirmed">Orders whose customer was told "sold" (even if cancelled later).</param>
/// <param name="Rejected">Layers 2+: orders refused before the customer was told "sold".</param>
/// <param name="Cancelled">Orders taken and then cancelled: the customer impact.</param>
/// <param name="Unanswered">Confirmed orders that never heard back from Merkez.</param>
/// <param name="Oversell">Customers told "sold" beyond the units that exist.</param>
/// <param name="MissedSales">Units left on the shelf while customers wanted them.</param>
/// <param name="AverageLatencyMs">Mean time from order to Merkez's answer reaching the marketplace.</param>
/// <param name="MaxLatencyMs">Worst such time (an order that never heard back counts as its full wait).</param>
/// <param name="LostEvents">Events Merkez committed to but never published.</param>
/// <param name="DuplicateDeliveries">Extra copies of webhooks and broker messages.</param>
/// <param name="Conflicts">Optimistic concurrency conflicts Merkez retried.</param>
/// <param name="DuplicatesSkipped">Repeats the inbox recognized and ignored.</param>
/// <param name="DoubleTakes">Units taken a second time for an order that already had one.</param>
/// <param name="DurationMs">Virtual time until everything settled.</param>
public sealed record RunMetrics(
    int Customers,
    int TurnedAway,
    int Placed,
    int Confirmed,
    int Rejected,
    int Cancelled,
    int Unanswered,
    int Oversell,
    int MissedSales,
    int AverageLatencyMs,
    int MaxLatencyMs,
    int LostEvents,
    int DuplicateDeliveries,
    int Conflicts,
    int DuplicatesSkipped,
    int DoubleTakes,
    long DurationMs);
