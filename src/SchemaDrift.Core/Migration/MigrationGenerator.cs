using SchemaDrift.Core.Comparison;

namespace SchemaDrift.Core.Migration;

public class MigrationGenerator
{
    private readonly IMigrationWriter _writer;

    public MigrationGenerator(IMigrationWriter writer)
    {
        _writer = writer;
    }

    public string Generate(DiffResult diff)
    {
        var statements = new List<string>();

        // Process removals first (constraints, indexes, columns, tables)
        foreach (var change in diff.RemovedObjects.OrderBy(PriorityForRemoval))
        {
            var sql = _writer.WriteChange(change);
            if (!string.IsNullOrWhiteSpace(sql))
                statements.Add(sql);
        }

        // Process additions (tables, columns, indexes, constraints)
        foreach (var change in diff.AddedObjects.OrderBy(PriorityForAddition))
        {
            var sql = _writer.WriteChange(change);
            if (!string.IsNullOrWhiteSpace(sql))
                statements.Add(sql);
        }

        // Process modifications
        foreach (var change in diff.ModifiedObjects)
        {
            var sql = _writer.WriteChange(change);
            if (!string.IsNullOrWhiteSpace(sql))
                statements.Add(sql);
        }

        if (statements.Count == 0)
            return "-- No migration needed. Schemas are identical.";

        var header = _writer.WriteHeader(diff);
        var footer = _writer.WriteFooter();

        return string.Join("\n\n", new[] { header }
            .Concat(statements)
            .Append(footer)
            .Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    private static int PriorityForRemoval(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Constraint => 0,
        ObjectType.Index => 1,
        ObjectType.Column => 2,
        ObjectType.View => 3,
        ObjectType.StoredProcedure => 4,
        ObjectType.Table => 5,
        _ => 99
    };

    private static int PriorityForAddition(SchemaChange change) => change.ObjectType switch
    {
        ObjectType.Table => 0,
        ObjectType.Column => 1,
        ObjectType.Index => 2,
        ObjectType.Constraint => 3,
        ObjectType.View => 4,
        ObjectType.StoredProcedure => 5,
        _ => 99
    };
}

public interface IMigrationWriter
{
    string WriteChange(SchemaChange change);
    string WriteHeader(DiffResult diff);
    string WriteFooter();
}
