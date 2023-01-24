using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SchemaDrift.Core.Configuration;

public class SchemaDriftConfig
{
    public IgnoreConfig? Ignore { get; set; }
    public Dictionary<string, ConnectionAlias>? Connections { get; set; }

    public static SchemaDriftConfig Load(string yamlContent)
    {
        var deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        return deserializer.Deserialize<SchemaDriftConfig>(yamlContent);
    }

    public static SchemaDriftConfig LoadFromFile(string filePath)
    {
        if (!File.Exists(filePath))
            return new SchemaDriftConfig();

        var content = File.ReadAllText(filePath);
        return Load(content);
    }

    public static SchemaDriftConfig FindAndLoad(string? directory = null)
    {
        directory ??= Directory.GetCurrentDirectory();
        var configPath = Path.Combine(directory, ".schemadrift.yml");

        if (File.Exists(configPath))
            return LoadFromFile(configPath);

        // Check parent directories
        var parent = Directory.GetParent(directory);
        if (parent != null)
            return FindAndLoad(parent.FullName);

        return new SchemaDriftConfig();
    }
}

public class IgnoreConfig
{
    public List<IgnoreRule> Rules { get; set; } = new();
}

public class IgnoreRule
{
    public string? Pattern { get; set; }
    public string? Type { get; set; }
    public string? Schema { get; set; }
}

public class ConnectionAlias
{
    public string Provider { get; set; } = "postgres";
    public string ConnectionString { get; set; } = string.Empty;
}
