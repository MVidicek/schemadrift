using SchemaDrift.Core.Comparison;
using SchemaDrift.Core.Migration;

namespace SchemaDrift.Tests;

public class MigrationGeneratorTests
{
    [Fact]
    public void AddColumn_GeneratesCorrectPostgresql()
    {
        var diff = new DiffResult
        {
            SourceName = "source_db",
            TargetName = "target_db",
            Changes = new List<SchemaChange>
            {
                new()
                {
                    ChangeType = ChangeType.Added,
                    ObjectType = ObjectType.Column,
                    ObjectName = "public.users.phone",
                    ParentObject = "public.users",
                    Details = "Column added: character varying(20) NULL",
                    TargetValue = "character varying(20)"
                }
            }
        };

        var writer = new PostgresMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        Assert.Contains("ALTER TABLE", sql);
        Assert.Contains("ADD COLUMN", sql);
        Assert.Contains("\"phone\"", sql);
        Assert.Contains("character varying(20)", sql);
        Assert.Contains("BEGIN;", sql);
        Assert.Contains("COMMIT;", sql);
    }

    [Fact]
    public void DropTable_GeneratesCorrectSqlServer()
    {
        var diff = new DiffResult
        {
            SourceName = "source_db",
            TargetName = "target_db",
            Changes = new List<SchemaChange>
            {
                new()
                {
                    ChangeType = ChangeType.Removed,
                    ObjectType = ObjectType.Table,
                    ObjectName = "dbo.temp_data",
                    Details = "Table removed"
                }
            }
        };

        var writer = new SqlServerMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        Assert.Contains("DROP TABLE IF EXISTS [dbo].[temp_data]", sql);
        Assert.Contains("BEGIN TRANSACTION;", sql);
        Assert.Contains("COMMIT TRANSACTION;", sql);
    }

    [Fact]
    public void EmptyDiff_GeneratesNoMigrationComment()
    {
        var diff = new DiffResult
        {
            SourceName = "a",
            TargetName = "b",
            Changes = new List<SchemaChange>()
        };

        var writer = new PostgresMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        Assert.Contains("No migration needed", sql);
    }

    [Fact]
    public void DropColumn_GeneratesCorrectPostgresql()
    {
        var diff = new DiffResult
        {
            SourceName = "source_db",
            TargetName = "target_db",
            Changes = new List<SchemaChange>
            {
                new()
                {
                    ChangeType = ChangeType.Removed,
                    ObjectType = ObjectType.Column,
                    ObjectName = "public.users.legacy_field",
                    ParentObject = "public.users",
                    Details = "Column removed: text",
                    SourceValue = "text"
                }
            }
        };

        var writer = new PostgresMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        Assert.Contains("DROP COLUMN", sql);
        Assert.Contains("\"legacy_field\"", sql);
    }

    [Fact]
    public void AddColumn_SqlServer_UsesBracketNotation()
    {
        var diff = new DiffResult
        {
            SourceName = "source_db",
            TargetName = "target_db",
            Changes = new List<SchemaChange>
            {
                new()
                {
                    ChangeType = ChangeType.Added,
                    ObjectType = ObjectType.Column,
                    ObjectName = "dbo.products.sku",
                    ParentObject = "dbo.products",
                    Details = "Column added",
                    TargetValue = "nvarchar(50)"
                }
            }
        };

        var writer = new SqlServerMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        Assert.Contains("[dbo].[products]", sql);
        Assert.Contains("[sku]", sql);
        Assert.Contains("ADD", sql);
    }

    [Fact]
    public void MultipleChanges_OrderedCorrectly()
    {
        var diff = new DiffResult
        {
            SourceName = "a",
            TargetName = "b",
            Changes = new List<SchemaChange>
            {
                new() { ChangeType = ChangeType.Added, ObjectType = ObjectType.Column, ObjectName = "public.t.col", ParentObject = "public.t", TargetValue = "text" },
                new() { ChangeType = ChangeType.Removed, ObjectType = ObjectType.Table, ObjectName = "public.old_table", Details = "Table removed" },
                new() { ChangeType = ChangeType.Added, ObjectType = ObjectType.Table, ObjectName = "public.new_table", Details = "Table added" }
            }
        };

        var writer = new PostgresMigrationWriter();
        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        // Removals should come before additions
        var dropIdx = sql.IndexOf("DROP TABLE");
        var createIdx = sql.IndexOf("CREATE TABLE");
        Assert.True(dropIdx < createIdx, "DROP should come before CREATE");
    }
}
