using System.Globalization;
using System.Text.Json;
using LastOne.Simulation.Recording;

namespace LastOne.Recorder;

internal static class Cli
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: record [--out DIR] [--seed N] [--seeds N] | table [--seed N] [--seeds N]");
            return 2;
        }

        var seed = Option(args, "--seed", 42);
        var seeds = Option(args, "--seeds", 40);
        switch (args[0])
        {
            case "record":
                Record(args.SkipWhile(a => a != "--out").Skip(1).FirstOrDefault() ?? "web/public/runs", seed, seeds);
                return 0;
            case "table":
                Console.Write(MarkdownTables.Render(Catalog.Build(seed, seeds)));
                return 0;
            default:
                Console.Error.WriteLine($"unknown command: {args[0]}");
                return 2;
        }
    }

    private static void Record(string outDir, int seed, int seeds)
    {
        Directory.CreateDirectory(outDir);
        var catalog = Catalog.Build(seed, seeds);
        long bytes = 0;
        foreach (var (entry, record) in catalog.Recordings)
        {
            var json = RunJson.Serialize(record);
            File.WriteAllText(Path.Combine(outDir, entry.File), json);
            bytes += json.Length;
        }

        var index = JsonSerializer.Serialize(catalog.Index, RunJson.Options);
        File.WriteAllText(Path.Combine(outDir, "index.json"), index);
        Console.WriteLine(
            $"{catalog.Recordings.Count} recordings, {bytes / 1024} KiB, index {index.Length / 1024} KiB -> {outDir}");
    }

    private static int Option(string[] args, string name, int fallback)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? int.Parse(args[i + 1], CultureInfo.InvariantCulture) : fallback;
    }
}
