namespace LastOne.Application;

/// <summary>
/// Which of the lab's fixes are switched on. The layers are meant to be read as a ladder (see
/// <see cref="UpTo"/>), but every switch is independent so a test can, for example, try an inbox without an
/// outbox and see why that is not enough.
/// </summary>
/// <param name="StockEvents">Layer 1: Merkez publishes an event whenever stock changes.</param>
/// <param name="CentralReservation">Layer 2: marketplaces reserve at Merkez before they confirm.</param>
/// <param name="Outbox">Layer 3: events are written in the same transaction as the stock change.</param>
/// <param name="Inbox">Layer 4: Merkez remembers processed message ids and ignores repeats.</param>
public sealed record LayerSet(bool StockEvents, bool CentralReservation, bool Outbox, bool Inbox)
{
    public const int MaxLevel = 4;

    public static LayerSet UpTo(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, MaxLevel);
        return new LayerSet(
            StockEvents: level >= 1,
            CentralReservation: level >= 2,
            Outbox: level >= 3,
            Inbox: level >= 4);
    }

    /// <summary>The highest ladder step whose switches are all on.</summary>
    public int Level =>
        !StockEvents ? 0 : !CentralReservation ? 1 : !Outbox ? 2 : !Inbox ? 3 : 4;
}
