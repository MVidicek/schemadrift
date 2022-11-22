using Dapper;
using Microsoft.Data.SqlClient;
using SchemaDrift.Core.Models;
using Index = SchemaDrift.Core.Models.Index;

namespace SchemaDrift.Core.Introspection;

public class SqlServerIntrospector : ISchemaIntrospector
{
    public string ProviderName => "sqlserver";

    public async Task<DatabaseSchema> IntrospectAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        var schema = new DatabaseSchema
        {
            DatabaseName = connection.Database,
            Provider = ProviderName,
            IntrospectedAt = DateTime.UtcNow
        };

        schema.Tables = await ReadTablesAsync(connection);
        schema.Views = await ReadViewsAsync(connection);
        schema.StoredProcedures = await ReadStoredProceduresAsync(connection);

        return schema;
    }

    private async Task<List<Table>> ReadTablesAsync(SqlConnection connection)
    {
        const string sql = @"
            SELECT
                s.name AS [Schema],
                t.name AS TableName
            FROM sys.tables t
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            WHERE t.is_ms_shipped = 0
            ORDER BY s.name, t.name;";

        var tableRows = await connection.QueryAsync<Table>(sql);
        var tables = tableRows.ToList();

        foreach (var table in tables)
        {
            table.Columns = await ReadColumnsAsync(connection, table.Schema, table.TableName);
            table.Indexes = await ReadIndexesAsync(connection, table.Schema, table.TableName);
            table.Constraints = await ReadConstraintsAsync(connection, table.Schema, table.TableName);
        }

        return tables;
    }

    private async Task<List<Column>> ReadColumnsAsync(SqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                c.name AS Name,
                tp.name AS DataType,
                c.is_nullable AS IsNullable,
                dc.definition AS DefaultValue,
                c.max_length AS MaxLength,
                c.precision AS [Precision],
                c.scale AS Scale,
                c.column_id AS OrdinalPosition
            FROM sys.columns c
            JOIN sys.tables t ON c.object_id = t.object_id
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            JOIN sys.types tp ON c.user_type_id = tp.user_type_id
            LEFT JOIN sys.default_constraints dc ON c.default_object_id = dc.object_id
            WHERE s.name = @Schema AND t.name = @TableName
            ORDER BY c.column_id;";

        var columns = await connection.QueryAsync<Column>(sql, new { Schema = schema, TableName = tableName });
        return columns.ToList();
    }

    private async Task<List<Index>> ReadIndexesAsync(SqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                i.name AS Name,
                t.name AS TableName,
                i.is_unique AS IsUnique,
                CASE i.type WHEN 1 THEN 1 ELSE 0 END AS IsClustered,
                i.filter_definition AS FilterExpression,
                STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS ColumnList
            FROM sys.indexes i
            JOIN sys.tables t ON i.object_id = t.object_id
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
            JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
            WHERE s.name = @Schema
              AND t.name = @TableName
              AND i.is_primary_key = 0
              AND i.type > 0
            GROUP BY i.name, t.name, i.is_unique, i.type, i.filter_definition
            ORDER BY i.name;";

        var rows = await connection.QueryAsync(sql, new { Schema = schema, TableName = tableName });
        return rows.Select(r => new Index
        {
            Name = r.Name,
            TableName = r.TableName,
            IsUnique = r.IsUnique,
            IsClustered = r.IsClustered,
            FilterExpression = r.FilterExpression as string,
            Columns = ((string)r.ColumnList).Split(',').ToList()
        }).ToList();
    }

    private async Task<List<Constraint>> ReadConstraintsAsync(SqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                kc.name AS Name,
                kc.type_desc AS ConstraintType,
                STRING_AGG(col.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal) AS ColumnList,
                fk_schema.name + '.' + fk_table.name AS ReferencedTable,
                STRING_AGG(fk_col.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS ReferencedColumnList
            FROM sys.key_constraints kc
            JOIN sys.tables t ON kc.parent_object_id = t.object_id
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            JOIN sys.index_columns ic ON kc.unique_index_id = ic.index_id AND kc.parent_object_id = ic.object_id
            JOIN sys.columns col ON ic.object_id = col.object_id AND ic.column_id = col.column_id
            LEFT JOIN sys.foreign_keys fk ON kc.object_id = fk.object_id
            LEFT JOIN sys.tables fk_table ON fk.referenced_object_id = fk_table.object_id
            LEFT JOIN sys.schemas fk_schema ON fk_table.schema_id = fk_schema.schema_id
            LEFT JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            LEFT JOIN sys.columns fk_col ON fkc.referenced_object_id = fk_col.object_id AND fkc.referenced_column_id = fk_col.column_id
            WHERE s.name = @Schema AND t.name = @TableName
            GROUP BY kc.name, kc.type_desc, fk_schema.name, fk_table.name

            UNION ALL

            SELECT
                fk.name AS Name,
                'FOREIGN_KEY' AS ConstraintType,
                STRING_AGG(pc.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS ColumnList,
                rs.name + '.' + rt.name AS ReferencedTable,
                STRING_AGG(rc.name, ',') WITHIN GROUP (ORDER BY fkc.constraint_column_id) AS ReferencedColumnList
            FROM sys.foreign_keys fk
            JOIN sys.tables t ON fk.parent_object_id = t.object_id
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
            JOIN sys.columns pc ON fkc.parent_object_id = pc.object_id AND fkc.parent_column_id = pc.column_id
            JOIN sys.tables rt ON fkc.referenced_object_id = rt.object_id
            JOIN sys.schemas rs ON rt.schema_id = rs.schema_id
            JOIN sys.columns rc ON fkc.referenced_object_id = rc.object_id AND fkc.referenced_column_id = rc.column_id
            WHERE s.name = @Schema AND t.name = @TableName
            GROUP BY fk.name, rs.name, rt.name
            ORDER BY Name;";

        var rows = await connection.QueryAsync(sql, new { Schema = schema, TableName = tableName });
        return rows.Select(r => new Constraint
        {
            Name = r.Name,
            Type = MapConstraintType((string)r.ConstraintType),
            Columns = ((string)r.ColumnList).Split(',').ToList(),
            ReferencedTable = r.ReferencedTable as string,
            ReferencedColumns = r.ReferencedColumnList != null
                ? ((string)r.ReferencedColumnList).Split(',').ToList()
                : new List<string>()
        }).ToList();
    }

    private async Task<List<View>> ReadViewsAsync(SqlConnection connection)
    {
        const string sql = @"
            SELECT
                s.name AS [Schema],
                v.name AS Name,
                m.definition AS Definition
            FROM sys.views v
            JOIN sys.schemas s ON v.schema_id = s.schema_id
            JOIN sys.sql_modules m ON v.object_id = m.object_id
            WHERE v.is_ms_shipped = 0
            ORDER BY s.name, v.name;";

        var views = await connection.QueryAsync<View>(sql);
        return views.ToList();
    }

    private async Task<List<StoredProcedure>> ReadStoredProceduresAsync(SqlConnection connection)
    {
        const string sql = @"
            SELECT
                s.name AS [Schema],
                p.name AS Name,
                m.definition AS Definition
            FROM sys.procedures p
            JOIN sys.schemas s ON p.schema_id = s.schema_id
            JOIN sys.sql_modules m ON p.object_id = m.object_id
            WHERE p.is_ms_shipped = 0
            ORDER BY s.name, p.name;";

        var procs = await connection.QueryAsync<StoredProcedure>(sql);
        return procs.ToList();
    }

    private static ConstraintType MapConstraintType(string sqlServerType) => sqlServerType switch
    {
        "PRIMARY_KEY_CONSTRAINT" => ConstraintType.PrimaryKey,
        "FOREIGN_KEY_CONSTRAINT" or "FOREIGN_KEY" => ConstraintType.ForeignKey,
        "UNIQUE_CONSTRAINT" => ConstraintType.Unique,
        "CHECK_CONSTRAINT" => ConstraintType.Check,
        _ => ConstraintType.Check
    };
}
