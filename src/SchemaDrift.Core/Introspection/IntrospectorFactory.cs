namespace SchemaDrift.Core.Introspection;

public static class IntrospectorFactory
{
    public static ISchemaIntrospector Create(string provider)
    {
        return provider.ToLowerInvariant() switch
        {
            "postgres" or "postgresql" or "pg" => new PostgresIntrospector(),
            "sqlserver" or "mssql" => new SqlServerIntrospector(),
            _ => throw new ArgumentException($"Unsupported provider: {provider}. Use 'postgres' or 'sqlserver'.")
        };
    }
}
