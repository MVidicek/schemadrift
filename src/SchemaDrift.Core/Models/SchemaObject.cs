namespace SchemaDrift.Core.Models;

public abstract class SchemaObject
{
    public string Name { get; set; } = string.Empty;
    public string Schema { get; set; } = "public";

    public string FullName => string.IsNullOrEmpty(Schema) ? Name : $"{Schema}.{Name}";

    public override string ToString() => FullName;

    public override bool Equals(object? obj)
    {
        if (obj is SchemaObject other)
            return string.Equals(FullName, other.FullName, StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public override int GetHashCode() =>
        StringComparer.OrdinalIgnoreCase.GetHashCode(FullName);
}
