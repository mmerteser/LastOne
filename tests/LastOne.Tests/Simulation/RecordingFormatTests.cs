using System.Reflection;
using System.Text.Json;
using LastOne.Application;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Tests.Simulation;

/// <summary>Keeps the documented format (docs/kayit-semasi.md and the JSON Schema) in step with the code.</summary>
public sealed class RecordingFormatTests
{
    private static readonly string Docs = Path.Combine(RepoRoot(), "docs");

    private static IEnumerable<string> AllKinds() => typeof(TraceKinds)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (string)f.GetValue(null)!);

    [Fact]
    public void Every_event_kind_is_documented_and_in_the_schema()
    {
        var page = File.ReadAllText(Path.Combine(Docs, "kayit-semasi.md"));
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "schema", "lastone.run.schema.json")));
        var schemaKinds = schema.RootElement
            .GetProperty("properties").GetProperty("events").GetProperty("items")
            .GetProperty("properties").GetProperty("k").GetProperty("enum")
            .EnumerateArray().Select(e => e.GetString()).ToHashSet();

        Assert.All(AllKinds(), kind =>
        {
            Assert.Contains($"`{kind}`", page);
            Assert.Contains(kind, schemaKinds);
        });
    }

    [Fact]
    public void Recordings_use_only_documented_kinds_and_notes()
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "schema", "lastone.run.schema.json")));
        var item = schema.RootElement.GetProperty("properties").GetProperty("events").GetProperty("items").GetProperty("properties");
        var notes = item.GetProperty("n").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToHashSet();
        var messageKinds = item.GetProperty("mk").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).ToHashSet();

        foreach (var fault in Enum.GetValues<FaultKind>())
        {
            for (var level = 0; level <= LayerSet.MaxLevel; level++)
            {
                var run = ScenarioRunner.Run(new ScenarioSettings { Layers = LayerSet.UpTo(level), Fault = fault });
                Assert.All(run.Events.Where(e => e.Note is not null), e => Assert.Contains(e.Note, notes));
                Assert.All(run.Events.Where(e => e.MessageKind is not null), e => Assert.Contains(e.MessageKind, messageKinds));
                Assert.Equal(run.Events.OrderBy(e => e.T).Select(e => e.T), run.Events.Select(e => e.T));
            }
        }
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LastOne.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
