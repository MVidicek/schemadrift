using System.Text.Json;
using System.Text.Json.Serialization;
using SchemaDrift.Core.Comparison;

namespace SchemaDrift.Core.Reports;

public class JsonReportGenerator
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public string Generate(DiffResult diff)
    {
        var report = new
        {
            diff.SourceName,
            diff.TargetName,
            diff.ComparedAt,
            Summary = diff.GetSummary(),
            diff.HasDrift,
            diff.Changes
        };

        return JsonSerializer.Serialize(report, Options);
    }

    public async Task WriteToFileAsync(DiffResult diff, string outputPath)
    {
        var json = Generate(diff);
        await File.WriteAllTextAsync(outputPath, json);
    }
}
