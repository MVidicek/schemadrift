using SchemaDrift.Core.Comparison;

namespace SchemaDrift.Core.Migration;

public class PostgresMigrationWriter : IMigrationWriter
{
    public string WriteHeader(DiffResult diff)
    {
        return $"""
            -- SchemaDrift Migration Script (PostgreSQL)
            -- Generated: {diff.ComparedAt:yyyy-MM-dd HH:mm:ss} UTC
            -- Source: {diff.SourceName}
            -- Target: {diff.TargetName}
            -- Changes: {diff.Changes.Count}

            BEGIN;
            """;
    }

    public string WriteFooter()
    {
        return "COMMIT;";
    }

    public string WriteChange(SchemaChange change)
    {
        return change.ChangeType switch
        {
            ChangeType.Added => WriteAdd(change),
            ChangeType.Removed => WriteRemove(change),
            ChangeType.Modified => WriteModify(change),
            _ => $"-- Unsupported change: {change}"
        };
    }

    private string WriteAdd(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Table => $"CREATE TABLE {QuoteName(change.ObjectName)} (\n    -- columns to be defined\n);",
        ObjectType.Column => WriteAddColumn(change),
        ObjectType.Index => $"CREATE INDEX {QuoteSimpleName(change.ObjectName)} ON {QuoteName(change.ParentObject ?? "unknown")} (/* columns */);",
        ObjectType.Constraint => $"ALTER TABLE {QuoteName(change.ParentObject ?? "unknown")} ADD CONSTRAINT {QuoteSimpleName(change.ObjectName)} /* constraint definition */;",
        ObjectType.View => $"CREATE VIEW {QuoteName(change.ObjectName)} AS\n    {change.TargetValue ?? "SELECT 1"};",
        ObjectType.StoredProcedure => change.TargetValue ?? $"-- Add stored procedure: {change.ObjectName}",
        _ => $"-- Add: {change}"
    };

    private string WriteRemove(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Table => $"DROP TABLE IF EXISTS {QuoteName(change.ObjectName)};",
        ObjectType.Column => WriteDropColumn(change),
        ObjectType.Index => $"DROP INDEX IF EXISTS {QuoteSimpleName(change.ObjectName)};",
        ObjectType.Constraint => $"ALTER TABLE {QuoteName(change.ParentObject ?? "unknown")} DROP CONSTRAINT IF EXISTS {QuoteSimpleName(change.ObjectName)};",
        ObjectType.View => $"DROP VIEW IF EXISTS {QuoteName(change.ObjectName)};",
        ObjectType.StoredProcedure => $"DROP FUNCTION IF EXISTS {QuoteName(change.ObjectName)};",
        _ => $"-- Remove: {change}"
    };

    private string WriteModify(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Column => WriteAlterColumn(change),
        ObjectType.View => $"CREATE OR REPLACE VIEW {QuoteName(change.ObjectName)} AS\n    {change.TargetValue ?? "SELECT 1"};",
        ObjectType.StoredProcedure => $"CREATE OR REPLACE {change.TargetValue ?? $"-- Modify stored procedure: {change.ObjectName}"}",
        _ => $"-- Modify {change.ObjectType}: {change.ObjectName}\n-- {change.Details}"
    };

    private string WriteAddColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        var dataType = change.TargetValue ?? "text";
        return $"ALTER TABLE {QuoteName(tableName)} ADD COLUMN {QuoteSimpleName(columnName)} {dataType};";
    }

    private string WriteDropColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        return $"ALTER TABLE {QuoteName(tableName)} DROP COLUMN IF EXISTS {QuoteSimpleName(columnName)};";
    }

    private string WriteAlterColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        var lines = new List<string> { $"-- Modify column: {change.Details}" };

        if (change.TargetValue != null)
        {
            lines.Add($"ALTER TABLE {QuoteName(tableName)} ALTER COLUMN {QuoteSimpleName(columnName)} TYPE {change.TargetValue};");
        }

        if (change.Details.Contains("nullable"))
        {
            var setNull = change.Details.Contains("→ True") ? "DROP NOT NULL" : "SET NOT NULL";
            lines.Add($"ALTER TABLE {QuoteName(tableName)} ALTER COLUMN {QuoteSimpleName(columnName)} {setNull};");
        }

        return string.Join("\n", lines);
    }

    private static string QuoteName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "\"unknown\"";
        var parts = name.Split('.');
        return string.Join(".", parts.Select(p => $"\"{p}\""));
    }

    private static string QuoteSimpleName(string name) => $"\"{name}\"";
}
