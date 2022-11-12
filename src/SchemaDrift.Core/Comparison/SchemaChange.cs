namespace SchemaDrift.Core.Comparison;

public class SchemaChange
{
    public ChangeType ChangeType { get; set; }
    public ObjectType ObjectType { get; set; }
    public string ObjectName { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string? SourceValue { get; set; }
    public string? TargetValue { get; set; }
    public string? ParentObject { get; set; }

    public override string ToString() =>
        $"[{ChangeType}] {ObjectType}: {ObjectName} — {Details}";
}

public enum ChangeType
{
    Added,
    Removed,
    Modified
}

public enum ObjectType
{
    Table,
    Column,
    Index,
    Constraint,
    View,
    StoredProcedure
}
