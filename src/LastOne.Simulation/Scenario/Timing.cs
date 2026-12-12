namespace LastOne.Simulation.Scenario;

/// <summary>
/// The latency model. These are assumptions, not measurements: they are chosen to be plausible for services in
/// one data centre talking to marketplaces over the internet, and every recording stores the values it used.
/// </summary>
public sealed record Timing
{
    /// <summary>One way, marketplace to Merkez or back.</summary>
    public MsRange Http { get; init; } = new(15, 60);

    /// <summary>Broker publish to delivery.</summary>
    public MsRange Broker { get; init; } = new(5, 40);

    public MsRange DbRead { get; init; } = new(3, 10);

    public MsRange DbWrite { get; init; } = new(3, 10);

    /// <summary>Pause before retrying after an optimistic concurrency conflict.</summary>
    public MsRange ConflictBackoff { get; init; } = new(1, 8);

    /// <summary>Requests Merkez works on at once.</summary>
    public int MerkezWorkers { get; init; } = 8;

    /// <summary>Attempts per request before Merkez gives up on conflicts and answers with an error.</summary>
    public int MaxCommitAttempts { get; init; } = 10;

    public int PollIntervalMs { get; init; } = 5_000;

    /// <summary>How long a marketplace waits for Merkez to answer a webhook before sending it again.</summary>
    public int ClientTimeoutMs { get; init; } = 3_000;

    public int RetryBackoffMs { get; init; } = 400;

    /// <summary>How long a marketplace waits for Merkez's verdict on an order before giving up.</summary>
    public int OrderTimeoutMs { get; init; } = 30_000;

    public int OutboxPollMs { get; init; } = 200;

    public int OutboxBatchSize { get; init; } = 50;
}
