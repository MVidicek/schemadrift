namespace SchemaDrift.Core.Models;

public class DatabaseSchema
{
    public string DatabaseName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public DateTime IntrospectedAt { get; set; } = DateTime.UtcNow;

    public List<Table> Tables { get; set; } = new();
    public List<View> Views { get; set; } = new();
    public List<StoredProcedure> StoredProcedures { get; set; } = new();

    public Table? FindTable(string schema, string name) =>
        Tables.FirstOrDefault(t =>
            string.Equals(t.Schema, schema, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(t.TableName, name, StringComparison.OrdinalIgnoreCase));

    public Table? FindTable(string fullName)
    {
        var parts = fullName.Split('.', 2);
        return parts.Length == 2
            ? FindTable(parts[0], parts[1])
            : FindTable("public", parts[0]);
    }

    public int TotalObjectCount =>
        Tables.Count + Views.Count + StoredProcedures.Count;
}
