namespace LastOne.Simulation.Scenario;

/// <summary>The failure injected into a run. One at a time keeps the cause of every number visible.</summary>
public enum FaultKind
{
    None,

    /// <summary>The broker refuses publishes and holds deliveries for a while.</summary>
    BrokerDown,

    /// <summary>Some webhooks and some broker deliveries arrive twice.</summary>
    Duplicate,

    /// <summary>Every network hop gets slower, enough for some requests to time out and be retried.</summary>
    Delay,

    /// <summary>Merkez dies right after committing, before it answers or publishes; then it restarts.</summary>
    ConsumerCrash,
}
