namespace SchemaDrift.Core.Models;

public class Table : SchemaObject
{
    public string TableName
    {
        get => Name;
        set => Name = value;
    }

    public List<Column> Columns { get; set; } = new();
    public List<Index> Indexes { get; set; } = new();
    public List<Constraint> Constraints { get; set; } = new();

    public Column? FindColumn(string name) =>
        Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}
