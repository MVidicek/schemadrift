namespace SchemaDrift.Core.Comparison;

public class DiffResult
{
    public string SourceName { get; set; } = string.Empty;
    public string TargetName { get; set; } = string.Empty;
    public DateTime ComparedAt { get; set; } = DateTime.UtcNow;
    public List<SchemaChange> Changes { get; set; } = new();

    public bool HasDrift => Changes.Count > 0;

    public IEnumerable<SchemaChange> AddedObjects =>
        Changes.Where(c => c.ChangeType == ChangeType.Added);

    public IEnumerable<SchemaChange> RemovedObjects =>
        Changes.Where(c => c.ChangeType == ChangeType.Removed);

    public IEnumerable<SchemaChange> ModifiedObjects =>
        Changes.Where(c => c.ChangeType == ChangeType.Modified);

    public IEnumerable<SchemaChange> ByObjectType(ObjectType type) =>
        Changes.Where(c => c.ObjectType == type);

    public DiffSummary GetSummary() => new()
    {
        TotalChanges = Changes.Count,
        Added = AddedObjects.Count(),
        Removed = RemovedObjects.Count(),
        Modified = ModifiedObjects.Count(),
        TablesAffected = Changes
            .Where(c => c.ObjectType == ObjectType.Table)
            .Select(c => c.ObjectName)
            .Union(Changes
                .Where(c => c.ParentObject != null)
                .Select(c => c.ParentObject!))
            .Distinct()
            .Count()
    };
}

public class DiffSummary
{
    public int TotalChanges { get; set; }
    public int Added { get; set; }
    public int Removed { get; set; }
    public int Modified { get; set; }
    public int TablesAffected { get; set; }
}
