using System.Text.Json;
using System.Text.Json.Serialization;

namespace LastOne.Application.Contracts;

/// <summary>The wire and outbox format of <see cref="MerkezEvent"/>.</summary>
public static class EventJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(MerkezEvent message) => JsonSerializer.Serialize(message, Options);

    public static MerkezEvent Deserialize(string json) =>
        JsonSerializer.Deserialize<MerkezEvent>(json, Options) ?? throw new JsonException("Empty event.");

    public static MerkezEvent Deserialize(ReadOnlySpan<byte> utf8) =>
        JsonSerializer.Deserialize<MerkezEvent>(utf8, Options) ?? throw new JsonException("Empty event.");
}
