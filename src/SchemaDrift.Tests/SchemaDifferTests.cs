using SchemaDrift.Core.Comparison;
using SchemaDrift.Core.Models;

namespace SchemaDrift.Tests;

public class SchemaDifferTests
{
    private readonly SchemaDiffer _differ = new();

    [Fact]
    public void IdenticalSchemas_ProduceEmptyDiff()
    {
        var schema = CreateSampleSchema();
        var clone = CreateSampleSchema();

        var result = _differ.Compare(schema, clone);

        Assert.False(result.HasDrift);
        Assert.Empty(result.Changes);
    }

    [Fact]
    public void AddedTable_IsDetected()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        target.Tables.Add(new Table
        {
            TableName = "audit_logs",
            Schema = "public",
            Columns = new List<Column>
            {
                new() { Name = "id", DataType = "integer", IsNullable = false, OrdinalPosition = 1 },
                new() { Name = "action", DataType = "text", IsNullable = false, OrdinalPosition = 2 }
            }
        });

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        var tableChange = Assert.Single(result.Changes.Where(c =>
            c.ObjectType == ObjectType.Table && c.ChangeType == ChangeType.Added));
        Assert.Equal("public.audit_logs", tableChange.ObjectName);
    }

    [Fact]
    public void RemovedColumn_IsDetected()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        var targetTable = target.Tables.First(t => t.TableName == "users");
        targetTable.Columns.RemoveAll(c => c.Name == "email");

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        var colChange = Assert.Single(result.Changes.Where(c =>
            c.ObjectType == ObjectType.Column && c.ChangeType == ChangeType.Removed));
        Assert.Contains("email", colChange.ObjectName);
    }

    [Fact]
    public void ModifiedColumnType_IsDetected()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        var targetCol = target.Tables
            .First(t => t.TableName == "users")
            .Columns.First(c => c.Name == "email");
        targetCol.DataType = "text";
        targetCol.MaxLength = null;

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        var colChange = Assert.Single(result.Changes.Where(c =>
            c.ObjectType == ObjectType.Column && c.ChangeType == ChangeType.Modified));
        Assert.Contains("type:", colChange.Details);
    }

    [Fact]
    public void RemovedTable_IsDetected()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        target.Tables.RemoveAll(t => t.TableName == "orders");

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        var tableChange = Assert.Single(result.Changes.Where(c =>
            c.ObjectType == ObjectType.Table && c.ChangeType == ChangeType.Removed));
        Assert.Equal("public.orders", tableChange.ObjectName);
    }

    [Fact]
    public void AddedIndex_IsDetected()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        target.Tables.First(t => t.TableName == "users").Indexes.Add(new Core.Models.Index
        {
            Name = "idx_users_email",
            TableName = "users",
            Columns = new List<string> { "email" },
            IsUnique = true
        });

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        Assert.Contains(result.Changes, c =>
            c.ObjectType == ObjectType.Index && c.ChangeType == ChangeType.Added);
    }

    [Fact]
    public void ModifiedView_IsDetected()
    {
        var source = CreateSampleSchema();
        source.Views.Add(new View { Name = "active_users", Schema = "public", Definition = "SELECT * FROM users WHERE active = true" });

        var target = CreateSampleSchema();
        target.Views.Add(new View { Name = "active_users", Schema = "public", Definition = "SELECT id, name FROM users WHERE active = true" });

        var result = _differ.Compare(source, target);

        Assert.True(result.HasDrift);
        Assert.Contains(result.Changes, c =>
            c.ObjectType == ObjectType.View && c.ChangeType == ChangeType.Modified);
    }

    [Fact]
    public void IgnoreRules_FilterOutMatchingChanges()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();
        target.Tables.Add(new Table { TableName = "temp_import", Schema = "public" });
        target.Tables.Add(new Table { TableName = "__EFMigrationsHistory", Schema = "public" });

        var rules = new IgnoreRuleEngine(new List<Core.Configuration.IgnoreRule>
        {
            new() { Pattern = "*temp*" },
            new() { Pattern = "*__EFMigrations*" }
        });

        var differ = new SchemaDiffer(rules);
        var result = differ.Compare(source, target);

        Assert.False(result.HasDrift);
        Assert.Empty(result.Changes);
    }

    [Fact]
    public void DiffSummary_HasCorrectCounts()
    {
        var source = CreateSampleSchema();
        var target = CreateSampleSchema();

        // Add a table
        target.Tables.Add(new Table { TableName = "products", Schema = "public" });

        // Remove a column
        target.Tables.First(t => t.TableName == "users")
            .Columns.RemoveAll(c => c.Name == "email");

        // Modify a column type
        target.Tables.First(t => t.TableName == "orders")
            .Columns.First(c => c.Name == "total").DataType = "numeric";

        var result = _differ.Compare(source, target);
        var summary = result.GetSummary();

        Assert.True(result.HasDrift);
        Assert.True(summary.TotalChanges >= 3);
        Assert.True(summary.Added >= 1);
        Assert.True(summary.Removed >= 1);
        Assert.True(summary.Modified >= 1);
    }

    private static DatabaseSchema CreateSampleSchema()
    {
        return new DatabaseSchema
        {
            DatabaseName = "test_db",
            Provider = "postgres",
            Tables = new List<Table>
            {
                new()
                {
                    TableName = "users",
                    Schema = "public",
                    Columns = new List<Column>
                    {
                        new() { Name = "id", DataType = "integer", IsNullable = false, OrdinalPosition = 1 },
                        new() { Name = "name", DataType = "character varying", MaxLength = 100, IsNullable = false, OrdinalPosition = 2 },
                        new() { Name = "email", DataType = "character varying", MaxLength = 255, IsNullable = false, OrdinalPosition = 3 },
                        new() { Name = "created_at", DataType = "timestamp without time zone", IsNullable = false, OrdinalPosition = 4 }
                    },
                    Indexes = new List<Core.Models.Index>(),
                    Constraints = new List<Constraint>
                    {
                        new() { Name = "users_pkey", Type = ConstraintType.PrimaryKey, Columns = new List<string> { "id" } }
                    }
                },
                new()
                {
                    TableName = "orders",
                    Schema = "public",
                    Columns = new List<Column>
                    {
                        new() { Name = "id", DataType = "integer", IsNullable = false, OrdinalPosition = 1 },
                        new() { Name = "user_id", DataType = "integer", IsNullable = false, OrdinalPosition = 2 },
                        new() { Name = "total", DataType = "decimal", Precision = 10, Scale = 2, IsNullable = false, OrdinalPosition = 3 },
                        new() { Name = "status", DataType = "character varying", MaxLength = 20, IsNullable = false, OrdinalPosition = 4 }
                    },
                    Indexes = new List<Core.Models.Index>(),
                    Constraints = new List<Constraint>
                    {
                        new() { Name = "orders_pkey", Type = ConstraintType.PrimaryKey, Columns = new List<string> { "id" } },
                        new() { Name = "orders_user_id_fkey", Type = ConstraintType.ForeignKey, Columns = new List<string> { "user_id" }, ReferencedTable = "public.users", ReferencedColumns = new List<string> { "id" } }
                    }
                }
            }
        };
    }
}
