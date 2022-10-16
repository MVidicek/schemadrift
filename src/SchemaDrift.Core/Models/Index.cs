namespace SchemaDrift.Core.Models;

public class Index
{
    public string Name { get; set; } = string.Empty;
    public string TableName { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = new();
    public bool IsUnique { get; set; }
    public bool IsClustered { get; set; }
    public string? FilterExpression { get; set; }

    public override string ToString() =>
        $"{Name} ({string.Join(", ", Columns)}){(IsUnique ? " UNIQUE" : "")}";
}
