using System.Text;
using SchemaDrift.Core.Comparison;

namespace SchemaDrift.Core.Reports;

public class MarkdownReportGenerator
{
    public string Generate(DiffResult diff)
    {
        var sb = new StringBuilder();
        var summary = diff.GetSummary();

        sb.AppendLine("# Schema Drift Report");
        sb.AppendLine();
        sb.AppendLine($"**Source:** {diff.SourceName}  ");
        sb.AppendLine($"**Target:** {diff.TargetName}  ");
        sb.AppendLine($"**Compared:** {diff.ComparedAt:yyyy-MM-dd HH:mm:ss} UTC  ");
        sb.AppendLine();

        if (!diff.HasDrift)
        {
            sb.AppendLine("> No schema drift detected. Schemas are identical.");
            return sb.ToString();
        }

        sb.AppendLine("## Summary");
        sb.AppendLine();
        sb.AppendLine($"| Metric | Count |");
        sb.AppendLine($"|--------|-------|");
        sb.AppendLine($"| Total changes | {summary.TotalChanges} |");
        sb.AppendLine($"| Added | {summary.Added} |");
        sb.AppendLine($"| Removed | {summary.Removed} |");
        sb.AppendLine($"| Modified | {summary.Modified} |");
        sb.AppendLine($"| Tables affected | {summary.TablesAffected} |");
        sb.AppendLine();

        sb.AppendLine("## Changes");
        sb.AppendLine();
        sb.AppendLine("| Change | Type | Object | Details |");
        sb.AppendLine("|--------|------|--------|---------|");

        foreach (var change in diff.Changes)
        {
            var icon = change.ChangeType switch
            {
                ChangeType.Added => "+",
                ChangeType.Removed => "-",
                ChangeType.Modified => "~",
                _ => "?"
            };

            sb.AppendLine($"| {icon} {change.ChangeType} | {change.ObjectType} | `{change.ObjectName}` | {EscapeMarkdown(change.Details)} |");
        }

        return sb.ToString();
    }

    public async Task WriteToFileAsync(DiffResult diff, string outputPath)
    {
        var markdown = Generate(diff);
        await File.WriteAllTextAsync(outputPath, markdown);
    }

    private static string EscapeMarkdown(string text) =>
        text.Replace("|", "\\|").Replace("\n", " ");
}
