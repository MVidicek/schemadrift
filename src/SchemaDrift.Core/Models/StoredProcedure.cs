namespace SchemaDrift.Core.Models;

public class StoredProcedure : SchemaObject
{
    public string Definition { get; set; } = string.Empty;
}
