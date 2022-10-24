using Dapper;
using Npgsql;
using SchemaDrift.Core.Models;
using Index = SchemaDrift.Core.Models.Index;

namespace SchemaDrift.Core.Introspection;

public class PostgresIntrospector : ISchemaIntrospector
{
    public string ProviderName => "postgres";

    public async Task<DatabaseSchema> IntrospectAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        var schema = new DatabaseSchema
        {
            DatabaseName = connection.Database ?? "unknown",
            Provider = ProviderName,
            IntrospectedAt = DateTime.UtcNow
        };

        var tables = await ReadTablesAsync(connection);
        schema.Tables = tables;
        schema.Views = await ReadViewsAsync(connection);
        schema.StoredProcedures = await ReadStoredProceduresAsync(connection);

        return schema;
    }

    private async Task<List<Table>> ReadTablesAsync(NpgsqlConnection connection)
    {
        const string sql = @"
            SELECT table_schema AS Schema, table_name AS TableName
            FROM information_schema.tables
            WHERE table_type = 'BASE TABLE'
              AND table_schema NOT IN ('pg_catalog', 'information_schema')
            ORDER BY table_schema, table_name;";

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

    private async Task<List<Column>> ReadColumnsAsync(NpgsqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                column_name AS Name,
                data_type AS DataType,
                CASE WHEN is_nullable = 'YES' THEN true ELSE false END AS IsNullable,
                column_default AS DefaultValue,
                character_maximum_length AS MaxLength,
                numeric_precision AS Precision,
                numeric_scale AS Scale,
                ordinal_position AS OrdinalPosition
            FROM information_schema.columns
            WHERE table_schema = @Schema AND table_name = @TableName
            ORDER BY ordinal_position;";

        var columns = await connection.QueryAsync<Column>(sql, new { Schema = schema, TableName = tableName });
        return columns.ToList();
    }

    private async Task<List<Index>> ReadIndexesAsync(NpgsqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                i.relname AS Name,
                t.relname AS TableName,
                ix.indisunique AS IsUnique,
                ix.indisclustered AS IsClustered,
                pg_get_expr(ix.indpred, ix.indrelid) AS FilterExpression,
                array_agg(a.attname ORDER BY array_position(ix.indkey, a.attnum)) AS column_names
            FROM pg_class t
            JOIN pg_index ix ON t.oid = ix.indrelid
            JOIN pg_class i ON i.oid = ix.indexrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY(ix.indkey)
            WHERE n.nspname = @Schema
              AND t.relname = @TableName
              AND NOT ix.indisprimary
            GROUP BY i.relname, t.relname, ix.indisunique, ix.indisclustered, ix.indpred, ix.indrelid
            ORDER BY i.relname;";

        var rows = await connection.QueryAsync(sql, new { Schema = schema, TableName = tableName });
        var indexes = new List<Index>();

        foreach (var row in rows)
        {
            var idx = new Index
            {
                Name = row.name,
                TableName = row.tablename,
                IsUnique = row.isunique,
                IsClustered = row.isclustered,
                FilterExpression = row.filterexpression as string
            };

            if (row.column_names is string[] colArray)
                idx.Columns = colArray.ToList();
            else if (row.column_names is IEnumerable<object> colEnum)
                idx.Columns = colEnum.Select(c => c.ToString()!).ToList();

            indexes.Add(idx);
        }

        return indexes;
    }

    private async Task<List<Constraint>> ReadConstraintsAsync(NpgsqlConnection connection, string schema, string tableName)
    {
        const string sql = @"
            SELECT
                tc.constraint_name AS Name,
                tc.constraint_type AS ConstraintType,
                kcu.column_name AS ColumnName,
                ccu.table_schema || '.' || ccu.table_name AS ReferencedTable,
                ccu.column_name AS ReferencedColumn
            FROM information_schema.table_constraints tc
            JOIN information_schema.key_column_usage kcu
                ON tc.constraint_name = kcu.constraint_name
                AND tc.table_schema = kcu.table_schema
            LEFT JOIN information_schema.constraint_column_usage ccu
                ON tc.constraint_name = ccu.constraint_name
                AND tc.table_schema = ccu.table_schema
                AND tc.constraint_type = 'FOREIGN KEY'
            WHERE tc.table_schema = @Schema
              AND tc.table_name = @TableName
            ORDER BY tc.constraint_name, kcu.ordinal_position;";

        var rows = await connection.QueryAsync(sql, new { Schema = schema, TableName = tableName });

        var grouped = rows.GroupBy(r => (string)r.name);
        var constraints = new List<Constraint>();

        foreach (var group in grouped)
        {
            var first = group.First();
            var constraint = new Constraint
            {
                Name = group.Key,
                Type = MapConstraintType((string)first.constrainttype),
                Columns = group.Select(r => (string)r.columnname).Distinct().ToList(),
                ReferencedTable = first.referencedtable as string,
                ReferencedColumns = group
                    .Where(r => r.referencedcolumn != null)
                    .Select(r => (string)r.referencedcolumn)
                    .Distinct()
                    .ToList()
            };
            constraints.Add(constraint);
        }

        return constraints;
    }

    private async Task<List<View>> ReadViewsAsync(NpgsqlConnection connection)
    {
        const string sql = @"
            SELECT
                table_schema AS Schema,
                table_name AS Name,
                view_definition AS Definition
            FROM information_schema.views
            WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
            ORDER BY table_schema, table_name;";

        var views = await connection.QueryAsync<View>(sql);
        return views.ToList();
    }

    private async Task<List<StoredProcedure>> ReadStoredProceduresAsync(NpgsqlConnection connection)
    {
        const string sql = @"
            SELECT
                n.nspname AS Schema,
                p.proname AS Name,
                pg_get_functiondef(p.oid) AS Definition
            FROM pg_proc p
            JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname NOT IN ('pg_catalog', 'information_schema')
              AND p.prokind IN ('f', 'p')
            ORDER BY n.nspname, p.proname;";

        var procs = await connection.QueryAsync<StoredProcedure>(sql);
        return procs.ToList();
    }

    private static ConstraintType MapConstraintType(string pgType) => pgType switch
    {
        "PRIMARY KEY" => ConstraintType.PrimaryKey,
        "FOREIGN KEY" => ConstraintType.ForeignKey,
        "UNIQUE" => ConstraintType.Unique,
        "CHECK" => ConstraintType.Check,
        _ => ConstraintType.Check
    };
}
