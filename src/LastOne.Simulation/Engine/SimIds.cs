namespace LastOne.Simulation.Engine;

/// <summary>Deterministic message ids: a running number packed into a <see cref="Guid"/> and back.</summary>
internal sealed class SimIds
{
    private int _next;

    public Guid Next() => ToGuid(++_next);

    public static Guid ToGuid(int number) => new(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    public static int ToNumber(Guid id) => BitConverter.ToInt32(id.ToByteArray(), 0);
}
