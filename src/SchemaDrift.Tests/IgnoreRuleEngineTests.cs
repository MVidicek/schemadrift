using SchemaDrift.Core.Comparison;
using SchemaDrift.Core.Configuration;

namespace SchemaDrift.Tests;

public class IgnoreRuleEngineTests
{
    [Theory]
    [InlineData("temp_import", "*_temp*", false)]
    [InlineData("temp_import", "*temp*", true)]
    [InlineData("__EFMigrationsHistory", "__EFMigrations*", true)]
    [InlineData("users", "__EFMigrations*", false)]
    [InlineData("data_backup_2023", "*backup*", true)]
    [InlineData("user_sessions", "user_*", true)]
    [InlineData("admin_users", "user_*", false)]
    public void MatchesPattern_WorksCorrectly(string input, string pattern, bool expected)
    {
        var result = IgnoreRuleEngine.MatchesPattern(input, pattern);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ShouldIgnore_MatchesType()
    {
        var rules = new IgnoreRuleEngine(new List<IgnoreRule>
        {
            new() { Type = "Table", Pattern = "*_temp" }
        });

        var tableChange = new SchemaChange
        {
            ObjectType = ObjectType.Table,
            ObjectName = "data_temp",
            ChangeType = ChangeType.Added
        };

        var columnChange = new SchemaChange
        {
            ObjectType = ObjectType.Column,
            ObjectName = "data_temp",
            ChangeType = ChangeType.Added
        };

        Assert.True(rules.ShouldIgnore(tableChange));
        Assert.False(rules.ShouldIgnore(columnChange));
    }

    [Fact]
    public void ShouldIgnore_WithoutType_MatchesAll()
    {
        var rules = new IgnoreRuleEngine(new List<IgnoreRule>
        {
            new() { Pattern = "*_temp" }
        });

        var tableChange = new SchemaChange
        {
            ObjectType = ObjectType.Table,
            ObjectName = "data_temp",
            ChangeType = ChangeType.Added
        };

        var indexChange = new SchemaChange
        {
            ObjectType = ObjectType.Index,
            ObjectName = "idx_temp",
            ChangeType = ChangeType.Added
        };

        Assert.True(rules.ShouldIgnore(tableChange));
        Assert.True(rules.ShouldIgnore(indexChange));
    }

    [Fact]
    public void ShouldIgnore_MultipleRules_MatchesAny()
    {
        var rules = new IgnoreRuleEngine(new List<IgnoreRule>
        {
            new() { Pattern = "*_temp" },
            new() { Pattern = "__EF*" },
            new() { Pattern = "sys_*" }
        });

        Assert.True(rules.ShouldIgnore(new SchemaChange { ObjectType = ObjectType.Table, ObjectName = "data_temp" }));
        Assert.True(rules.ShouldIgnore(new SchemaChange { ObjectType = ObjectType.Table, ObjectName = "__EFMigrationsHistory" }));
        Assert.True(rules.ShouldIgnore(new SchemaChange { ObjectType = ObjectType.Table, ObjectName = "sys_config" }));
        Assert.False(rules.ShouldIgnore(new SchemaChange { ObjectType = ObjectType.Table, ObjectName = "users" }));
    }

    [Fact]
    public void EmptyRules_NothingIgnored()
    {
        var rules = new IgnoreRuleEngine(new List<IgnoreRule>());

        var change = new SchemaChange
        {
            ObjectType = ObjectType.Table,
            ObjectName = "anything",
            ChangeType = ChangeType.Added
        };

        Assert.False(rules.ShouldIgnore(change));
    }

    [Fact]
    public void ConfigDeserialization_LoadsRules()
    {
        var yaml = """
            ignore:
              rules:
                - pattern: "*_temp"
                  type: Table
                - pattern: "__EFMigrations*"
            connections:
              dev:
                provider: postgres
                connection_string: "Host=localhost;Database=dev"
            """;

        var config = SchemaDriftConfig.Load(yaml);

        Assert.NotNull(config.Ignore);
        Assert.Equal(2, config.Ignore!.Rules.Count);
        Assert.Equal("*_temp", config.Ignore.Rules[0].Pattern);
        Assert.Equal("Table", config.Ignore.Rules[0].Type);
        Assert.NotNull(config.Connections);
        Assert.True(config.Connections!.ContainsKey("dev"));
    }
}
