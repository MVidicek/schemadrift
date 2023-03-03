using System.CommandLine;
using SchemaDrift.Core.Comparison;
using SchemaDrift.Core.Configuration;
using SchemaDrift.Core.Introspection;
using SchemaDrift.Core.Migration;
using SchemaDrift.Core.Reports;

var rootCommand = new RootCommand("SchemaDrift — Detect database schema differences across environments");

// compare command
var compareCommand = new Command("compare", "Compare two database schemas and detect drift");

var sourceOption = new Option<string>("--source", "Source database connection string") { IsRequired = true };
var targetOption = new Option<string>("--target", "Target database connection string") { IsRequired = true };
var providerOption = new Option<string>("--provider", () => "postgres", "Database provider (postgres|sqlserver)");
var formatOption = new Option<string>("--format", () => "json", "Output format (json|html|markdown)");
var outputOption = new Option<string?>("--output", "Output file path (prints to stdout if omitted)");
var failOnDriftOption = new Option<bool>("--fail-on-drift", () => false, "Exit with code 1 if drift is detected (for CI/CD)");
var configOption = new Option<string?>("--config", "Path to .schemadrift.yml config file");

compareCommand.AddOption(sourceOption);
compareCommand.AddOption(targetOption);
compareCommand.AddOption(providerOption);
compareCommand.AddOption(formatOption);
compareCommand.AddOption(outputOption);
compareCommand.AddOption(failOnDriftOption);
compareCommand.AddOption(configOption);

compareCommand.SetHandler(async (string source, string target, string provider, string format, string? output, bool failOnDrift, string? configPath) =>
{
    try
    {
        Console.Error.WriteLine($"SchemaDrift v1.0.0 — Comparing schemas...");
        Console.Error.WriteLine($"Provider: {provider}");

        var introspector = IntrospectorFactory.Create(provider);

        Console.Error.WriteLine("Reading source schema...");
        var sourceSchema = await introspector.IntrospectAsync(source);
        Console.Error.WriteLine($"  Found {sourceSchema.Tables.Count} tables, {sourceSchema.Views.Count} views");

        Console.Error.WriteLine("Reading target schema...");
        var targetSchema = await introspector.IntrospectAsync(target);
        Console.Error.WriteLine($"  Found {targetSchema.Tables.Count} tables, {targetSchema.Views.Count} views");

        // Load ignore rules
        IgnoreRuleEngine? ignoreRules = null;
        if (!string.IsNullOrEmpty(configPath))
        {
            var config = SchemaDriftConfig.LoadFromFile(configPath);
            ignoreRules = new IgnoreRuleEngine(config);
        }
        else
        {
            var config = SchemaDriftConfig.FindAndLoad();
            if (config.Ignore?.Rules?.Count > 0)
                ignoreRules = new IgnoreRuleEngine(config);
        }

        var differ = new SchemaDiffer(ignoreRules);
        var diff = differ.Compare(sourceSchema, targetSchema);

        var summary = diff.GetSummary();
        Console.Error.WriteLine();
        Console.Error.WriteLine($"Comparison complete: {summary.TotalChanges} change(s) detected");
        Console.Error.WriteLine($"  Added: {summary.Added}  Removed: {summary.Removed}  Modified: {summary.Modified}");

        // Generate report
        string reportContent = format.ToLowerInvariant() switch
        {
            "json" => new JsonReportGenerator().Generate(diff),
            "html" => new HtmlReportGenerator().Generate(diff),
            "markdown" or "md" => new MarkdownReportGenerator().Generate(diff),
            _ => throw new ArgumentException($"Unknown format: {format}")
        };

        if (!string.IsNullOrEmpty(output))
        {
            await File.WriteAllTextAsync(output, reportContent);
            Console.Error.WriteLine($"Report written to: {output}");
        }
        else
        {
            Console.WriteLine(reportContent);
        }

        if (failOnDrift && diff.HasDrift)
        {
            Console.Error.WriteLine("DRIFT DETECTED — exiting with code 1");
            Environment.ExitCode = 1;
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        Environment.ExitCode = 2;
    }
}, sourceOption, targetOption, providerOption, formatOption, outputOption, failOnDriftOption, configOption);

// report command (alias for compare with defaults)
var reportCommand = new Command("report", "Generate a drift report between two databases");
reportCommand.AddOption(sourceOption);
reportCommand.AddOption(targetOption);
reportCommand.AddOption(providerOption);
reportCommand.AddOption(formatOption);
reportCommand.AddOption(outputOption);
reportCommand.AddOption(configOption);

reportCommand.SetHandler(async (string source, string target, string provider, string format, string? output, string? configPath) =>
{
    try
    {
        var introspector = IntrospectorFactory.Create(provider);
        var sourceSchema = await introspector.IntrospectAsync(source);
        var targetSchema = await introspector.IntrospectAsync(target);

        IgnoreRuleEngine? ignoreRules = null;
        if (!string.IsNullOrEmpty(configPath))
        {
            var config = SchemaDriftConfig.LoadFromFile(configPath);
            ignoreRules = new IgnoreRuleEngine(config);
        }
        else
        {
            var config = SchemaDriftConfig.FindAndLoad();
            if (config.Ignore?.Rules?.Count > 0)
                ignoreRules = new IgnoreRuleEngine(config);
        }

        var differ = new SchemaDiffer(ignoreRules);
        var diff = differ.Compare(sourceSchema, targetSchema);

        string reportContent = format.ToLowerInvariant() switch
        {
            "json" => new JsonReportGenerator().Generate(diff),
            "html" => new HtmlReportGenerator().Generate(diff),
            "markdown" or "md" => new MarkdownReportGenerator().Generate(diff),
            _ => new JsonReportGenerator().Generate(diff)
        };

        if (!string.IsNullOrEmpty(output))
        {
            await File.WriteAllTextAsync(output, reportContent);
            Console.WriteLine($"Report saved to {output}");
        }
        else
        {
            Console.WriteLine(reportContent);
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        Environment.ExitCode = 2;
    }
}, sourceOption, targetOption, providerOption, formatOption, outputOption, configOption);

// migrate command
var migrateCommand = new Command("migrate", "Generate migration SQL from schema differences");
migrateCommand.AddOption(sourceOption);
migrateCommand.AddOption(targetOption);
migrateCommand.AddOption(providerOption);
migrateCommand.AddOption(outputOption);
migrateCommand.AddOption(configOption);

migrateCommand.SetHandler(async (string source, string target, string provider, string? output, string? configPath) =>
{
    try
    {
        var introspector = IntrospectorFactory.Create(provider);
        var sourceSchema = await introspector.IntrospectAsync(source);
        var targetSchema = await introspector.IntrospectAsync(target);

        IgnoreRuleEngine? ignoreRules = null;
        if (!string.IsNullOrEmpty(configPath))
        {
            var config = SchemaDriftConfig.LoadFromFile(configPath);
            ignoreRules = new IgnoreRuleEngine(config);
        }
        else
        {
            var config = SchemaDriftConfig.FindAndLoad();
            if (config.Ignore?.Rules?.Count > 0)
                ignoreRules = new IgnoreRuleEngine(config);
        }

        var differ = new SchemaDiffer(ignoreRules);
        var diff = differ.Compare(sourceSchema, targetSchema);

        IMigrationWriter writer = provider.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "pg" => new PostgresMigrationWriter(),
            "sqlserver" or "mssql" => new SqlServerMigrationWriter(),
            _ => new PostgresMigrationWriter()
        };

        var generator = new MigrationGenerator(writer);
        var sql = generator.Generate(diff);

        if (!string.IsNullOrEmpty(output))
        {
            await File.WriteAllTextAsync(output, sql);
            Console.WriteLine($"Migration script saved to {output}");
        }
        else
        {
            Console.WriteLine(sql);
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        Environment.ExitCode = 2;
    }
}, sourceOption, targetOption, providerOption, outputOption, configOption);

rootCommand.AddCommand(compareCommand);
rootCommand.AddCommand(reportCommand);
rootCommand.AddCommand(migrateCommand);

return await rootCommand.InvokeAsync(args);
