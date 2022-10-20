using SchemaDrift.Core.Models;

namespace SchemaDrift.Core.Introspection;

public interface ISchemaIntrospector
{
    string ProviderName { get; }
    Task<DatabaseSchema> IntrospectAsync(string connectionString);
}
