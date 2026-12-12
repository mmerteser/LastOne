using System.Globalization;
using System.Text;
using LastOne.Simulation.Scenario;

namespace LastOne.Recorder;

/// <summary>The measured tables, in the form the README and the development log use.</summary>
internal static class MarkdownTables
{
    public static string Render(Catalog catalog)
    {
        var sb = new StringBuilder();
        foreach (var fault in Enum.GetValues<FaultKind>())
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"### {fault} (senaryo {catalog.Index.Seed}; parantezde {catalog.Index.Seeds} farklı senaryonun ortalaması)");
            sb.AppendLine();
            sb.AppendLine("| Aşama | Fazla satış | İptal | Kaçan satış | Ort. gecikme (ms) | En kötü (ms) |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
            foreach (var (entry, _) in catalog.Recordings.Where(r => r.Entry.Fault == fault && r.Entry.SafetyStock == 0))
            {
                var avg = catalog.Index.Averages.Single(a => a.Fault == fault && a.Level == entry.Level && a.SafetyStock == 0);
                var m = entry.Metrics;
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"| {entry.Level} | {m.Oversell} ({avg.Oversell:0.#}) | {m.Cancelled} ({avg.Cancelled:0.#}) | {m.MissedSales} ({avg.MissedSales:0.#}) | {m.AverageLatencyMs} | {m.MaxLatencyMs} |");
            }

            sb.AppendLine();
        }

        sb.AppendLine(CultureInfo.InvariantCulture, $"### Emniyet stoğu ({catalog.Index.Seeds} farklı senaryonun ortalaması)");
        sb.AppendLine();
        sb.AppendLine("| Talep | Aşama | Emniyet stoğu | Fazla satış | Kaçan satış |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (var a in catalog.Index.SafetyStudy.OrderBy(a => a.Load).ThenBy(a => a.Level).ThenBy(a => a.SafetyStock))
        {
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"| {(a.Load == "burst" ? "ani (1,5 sn)" : "zamana yayılmış (20 sn)")} | {a.Level} | {a.SafetyStock} | {a.Oversell:0.##} | {a.MissedSales:0.##} |");
        }

        return sb.ToString();
    }
}
