using SchemaDrift.Core.Comparison;

namespace SchemaDrift.Core.Migration;

public class SqlServerMigrationWriter : IMigrationWriter
{
    public string WriteHeader(DiffResult diff)
    {
        return $"""
            -- SchemaDrift Migration Script (SQL Server)
            -- Generated: {diff.ComparedAt:yyyy-MM-dd HH:mm:ss} UTC
            -- Source: {diff.SourceName}
            -- Target: {diff.TargetName}
            -- Changes: {diff.Changes.Count}

            BEGIN TRANSACTION;
            """;
    }

    public string WriteFooter()
    {
        return "COMMIT TRANSACTION;";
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
        ObjectType.Table => $"CREATE TABLE {BracketName(change.ObjectName)} (\n    -- columns to be defined\n);",
        ObjectType.Column => WriteAddColumn(change),
        ObjectType.Index => $"CREATE INDEX {BracketSimple(change.ObjectName)} ON {BracketName(change.ParentObject ?? "unknown")} (/* columns */);",
        ObjectType.Constraint => $"ALTER TABLE {BracketName(change.ParentObject ?? "unknown")} ADD CONSTRAINT {BracketSimple(change.ObjectName)} /* constraint definition */;",
        ObjectType.View => $"CREATE VIEW {BracketName(change.ObjectName)} AS\n    {change.TargetValue ?? "SELECT 1"};",
        ObjectType.StoredProcedure => change.TargetValue ?? $"-- Add stored procedure: {change.ObjectName}",
        _ => $"-- Add: {change}"
    };

    private string WriteRemove(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Table => $"DROP TABLE IF EXISTS {BracketName(change.ObjectName)};",
        ObjectType.Column => WriteDropColumn(change),
        ObjectType.Index => WriteDropIndex(change),
        ObjectType.Constraint => $"ALTER TABLE {BracketName(change.ParentObject ?? "unknown")} DROP CONSTRAINT {BracketSimple(change.ObjectName)};",
        ObjectType.View => $"DROP VIEW IF EXISTS {BracketName(change.ObjectName)};",
        ObjectType.StoredProcedure => $"DROP PROCEDURE IF EXISTS {BracketName(change.ObjectName)};",
        _ => $"-- Remove: {change}"
    };

    private string WriteModify(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Column => WriteAlterColumn(change),
        ObjectType.View => $"ALTER VIEW {BracketName(change.ObjectName)} AS\n    {change.TargetValue ?? "SELECT 1"};",
        ObjectType.StoredProcedure => $"ALTER PROCEDURE {BracketName(change.ObjectName)} AS\n    {change.TargetValue ?? "-- procedure body"}",
        _ => $"-- Modify {change.ObjectType}: {change.ObjectName}\n-- {change.Details}"
    };

    private string WriteAddColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        var dataType = MapDataType(change.TargetValue ?? "nvarchar(max)");
        return $"ALTER TABLE {BracketName(tableName)} ADD {BracketSimple(columnName)} {dataType};";
    }

    private string WriteDropColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        return $"ALTER TABLE {BracketName(tableName)} DROP COLUMN {BracketSimple(columnName)};";
    }

    private string WriteDropIndex(SchemaChange change)
    {
        var table = change.ParentObject ?? "unknown";
        return $"DROP INDEX {BracketSimple(change.ObjectName)} ON {BracketName(table)};";
    }

    private string WriteAlterColumn(SchemaChange change)
    {
        var parts = change.ObjectName.Split('.');
        var columnName = parts.Last();
        var tableName = string.Join(".", parts.Take(parts.Length - 1));
        var dataType = MapDataType(change.TargetValue ?? "nvarchar(max)");

        // Only specify nullability if it actually changed, otherwise omit to preserve existing setting
        var nullClause = "";
        if (change.Details.Contains("nullable:"))
            nullClause = change.Details.Contains("→ True") ? " NULL" : " NOT NULL";

        return $"-- Modify column: {change.Details}\nALTER TABLE {BracketName(tableName)} ALTER COLUMN {BracketSimple(columnName)} {dataType}{nullClause};";
    }

    private static string MapDataType(string pgType) => pgType.ToLowerInvariant() switch
    {
        "text" => "nvarchar(max)",
        "boolean" => "bit",
        "integer" => "int",
        "bigint" => "bigint",
        "smallint" => "smallint",
        "real" => "real",
        "double precision" => "float",
        "timestamp without time zone" => "datetime2",
        "timestamp with time zone" => "datetimeoffset",
        "date" => "date",
        "uuid" => "uniqueidentifier",
        "bytea" => "varbinary(max)",
        "json" or "jsonb" => "nvarchar(max)",
        _ => pgType
    };

    private static string BracketName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "[unknown]";
        var parts = name.Split('.');
        return string.Join(".", parts.Select(p => $"[{p}]"));
    }

    private static string BracketSimple(string name) => $"[{name}]";
}
