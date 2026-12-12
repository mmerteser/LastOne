using System.Text.Json.Serialization;

namespace LastOne.Simulation.Recording;

/// <summary>
/// One line of a run's recording. The property names are short on purpose: a recording holds hundreds of
/// these and the static replay downloads them. Absent fields are left out of the JSON.
/// </summary>
/// <param name="T">Virtual time in milliseconds.</param>
/// <param name="K">Kind, one of <see cref="TraceKinds"/>.</param>
public sealed record TraceEvent(
    [property: JsonPropertyName("t")] long T,
    [property: JsonPropertyName("k")] string K)
{
    /// <summary>Marketplace: carsi, bedesten or pasaj.</summary>
    [JsonPropertyName("m")]
    public string? Marketplace { get; init; }

    /// <summary>Order (customer) number.</summary>
    [JsonPropertyName("o")]
    public int? Order { get; init; }

    /// <summary>Message or event number.</summary>
    [JsonPropertyName("id")]
    public int? Message { get; init; }

    /// <summary>Message kind, e.g. reserve or stockChanged.</summary>
    [JsonPropertyName("mk")]
    public string? MessageKind { get; init; }

    /// <summary>Available units at Merkez.</summary>
    [JsonPropertyName("a")]
    public int? Available { get; init; }

    /// <summary>Reserved units at Merkez.</summary>
    [JsonPropertyName("r")]
    public int? Reserved { get; init; }

    /// <summary>Stock version.</summary>
    [JsonPropertyName("v")]
    public int? Version { get; init; }

    /// <summary>Units a marketplace shows.</summary>
    [JsonPropertyName("s")]
    public int? Shown { get; init; }

    /// <summary>A count, e.g. rows stored in the outbox.</summary>
    [JsonPropertyName("c")]
    public int? Count { get; init; }

    /// <summary>A reason or source, e.g. timeout, retry, outbox.</summary>
    [JsonPropertyName("n")]
    public string? Note { get; init; }

    /// <summary>True for a duplicated delivery.</summary>
    [JsonPropertyName("d")]
    public bool? Duplicate { get; init; }
}
