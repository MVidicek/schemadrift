namespace SchemaDrift.Core.Models;

public class Constraint
{
    public string Name { get; set; } = string.Empty;
    public ConstraintType Type { get; set; }
    public List<string> Columns { get; set; } = new();
    public string? ReferencedTable { get; set; }
    public List<string> ReferencedColumns { get; set; } = new();

    public override string ToString() =>
        $"{Name} ({Type}: {string.Join(", ", Columns)})";
}

public enum ConstraintType
{
    PrimaryKey,
    ForeignKey,
    Unique,
    Check
}
