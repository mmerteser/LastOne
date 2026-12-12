using System.Text.Json;
using System.Text.Json.Serialization;

namespace LastOne.Simulation.Recording;

/// <summary>The JSON form of recordings (see docs/kayit-semasi.md).</summary>
public static class RunJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(RunRecord record) => JsonSerializer.Serialize(record, Options);

    public static RunRecord Deserialize(string json) =>
        JsonSerializer.Deserialize<RunRecord>(json, Options)
        ?? throw new JsonException("The recording is empty.");
}
