using SchemaDrift.Core.Models;

namespace SchemaDrift.Core.Comparison;

public class SchemaDiffer
{
    private readonly IgnoreRuleEngine? _ignoreRules;

    public SchemaDiffer(IgnoreRuleEngine? ignoreRules = null)
    {
        _ignoreRules = ignoreRules;
    }

    public DiffResult Compare(DatabaseSchema source, DatabaseSchema target)
    {
        var result = new DiffResult
        {
            SourceName = source.DatabaseName,
            TargetName = target.DatabaseName,
            ComparedAt = DateTime.UtcNow
        };

        CompareTables(source, target, result);
        CompareViews(source, target, result);
        CompareStoredProcedures(source, target, result);

        if (_ignoreRules != null)
        {
            result.Changes = result.Changes
                .Where(c => !_ignoreRules.ShouldIgnore(c))
                .ToList();
        }

        return result;
    }

    private void CompareTables(DatabaseSchema source, DatabaseSchema target, DiffResult result)
    {
        var sourceKeys = source.Tables.ToDictionary(t => t.FullName, StringComparer.OrdinalIgnoreCase);
        var targetKeys = target.Tables.ToDictionary(t => t.FullName, StringComparer.OrdinalIgnoreCase);

        // Tables in target but not in source = added
        foreach (var key in targetKeys.Keys.Except(sourceKeys.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.Table,
                ObjectName = key,
                Details = "Table added"
            });
        }

        // Tables in source but not in target = removed
        foreach (var key in sourceKeys.Keys.Except(targetKeys.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.Table,
                ObjectName = key,
                Details = "Table removed"
            });
        }

        // Tables in both = compare contents
        foreach (var key in sourceKeys.Keys.Intersect(targetKeys.Keys, StringComparer.OrdinalIgnoreCase))
        {
            CompareTableContents(sourceKeys[key], targetKeys[key], result);
        }
    }

    private void CompareTableContents(Table source, Table target, DiffResult result)
    {
        CompareColumns(source, target, result);
        CompareIndexes(source, target, result);
        CompareConstraints(source, target, result);
    }

    private void CompareColumns(Table source, Table target, DiffResult result)
    {
        var sourceColumns = source.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var targetColumns = target.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var name in targetColumns.Keys.Except(sourceColumns.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var col = targetColumns[name];
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.Column,
                ObjectName = $"{target.FullName}.{name}",
                ParentObject = target.FullName,
                Details = $"Column added: {col.FullDataType}{(col.IsNullable ? " NULL" : " NOT NULL")}",
                TargetValue = col.FullDataType
            });
        }

        foreach (var name in sourceColumns.Keys.Except(targetColumns.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var col = sourceColumns[name];
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.Column,
                ObjectName = $"{source.FullName}.{name}",
                ParentObject = source.FullName,
                Details = $"Column removed: {col.FullDataType}",
                SourceValue = col.FullDataType
            });
        }

        foreach (var name in sourceColumns.Keys.Intersect(targetColumns.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var sc = sourceColumns[name];
            var tc = targetColumns[name];
            var differences = new List<string>();

            if (!string.Equals(sc.DataType, tc.DataType, StringComparison.OrdinalIgnoreCase))
                differences.Add($"type: {sc.DataType} → {tc.DataType}");

            if (sc.IsNullable != tc.IsNullable)
                differences.Add($"nullable: {sc.IsNullable} → {tc.IsNullable}");

            if (sc.MaxLength != tc.MaxLength)
                differences.Add($"max_length: {sc.MaxLength} → {tc.MaxLength}");

            if (sc.Precision != tc.Precision)
                differences.Add($"precision: {sc.Precision} → {tc.Precision}");

            if (sc.Scale != tc.Scale)
                differences.Add($"scale: {sc.Scale} → {tc.Scale}");

            if (!string.Equals(sc.DefaultValue, tc.DefaultValue, StringComparison.OrdinalIgnoreCase))
                differences.Add($"default: {sc.DefaultValue ?? "(none)"} → {tc.DefaultValue ?? "(none)"}");

            if (differences.Count > 0)
            {
                result.Changes.Add(new SchemaChange
                {
                    ChangeType = ChangeType.Modified,
                    ObjectType = ObjectType.Column,
                    ObjectName = $"{source.FullName}.{name}",
                    ParentObject = source.FullName,
                    Details = string.Join("; ", differences),
                    SourceValue = sc.FullDataType,
                    TargetValue = tc.FullDataType
                });
            }
        }
    }

    private void CompareIndexes(Table source, Table target, DiffResult result)
    {
        var sourceIdx = source.Indexes.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);
        var targetIdx = target.Indexes.ToDictionary(i => i.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var name in targetIdx.Keys.Except(sourceIdx.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.Index,
                ObjectName = name,
                ParentObject = target.FullName,
                Details = $"Index added on ({string.Join(", ", targetIdx[name].Columns)})"
            });
        }

        foreach (var name in sourceIdx.Keys.Except(targetIdx.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.Index,
                ObjectName = name,
                ParentObject = source.FullName,
                Details = $"Index removed from ({string.Join(", ", sourceIdx[name].Columns)})"
            });
        }

        foreach (var name in sourceIdx.Keys.Intersect(targetIdx.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var si = sourceIdx[name];
            var ti = targetIdx[name];
            var diffs = new List<string>();

            if (!si.Columns.SequenceEqual(ti.Columns, StringComparer.OrdinalIgnoreCase))
                diffs.Add($"columns: ({string.Join(", ", si.Columns)}) → ({string.Join(", ", ti.Columns)})");

            if (si.IsUnique != ti.IsUnique)
                diffs.Add($"unique: {si.IsUnique} → {ti.IsUnique}");

            if (diffs.Count > 0)
            {
                result.Changes.Add(new SchemaChange
                {
                    ChangeType = ChangeType.Modified,
                    ObjectType = ObjectType.Index,
                    ObjectName = name,
                    ParentObject = source.FullName,
                    Details = string.Join("; ", diffs)
                });
            }
        }
    }

    private void CompareConstraints(Table source, Table target, DiffResult result)
    {
        var sourceCon = source.Constraints.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var targetCon = target.Constraints.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var name in targetCon.Keys.Except(sourceCon.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.Constraint,
                ObjectName = name,
                ParentObject = target.FullName,
                Details = $"Constraint added: {targetCon[name].Type}"
            });
        }

        foreach (var name in sourceCon.Keys.Except(targetCon.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.Constraint,
                ObjectName = name,
                ParentObject = source.FullName,
                Details = $"Constraint removed: {sourceCon[name].Type}"
            });
        }
    }

    private void CompareViews(DatabaseSchema source, DatabaseSchema target, DiffResult result)
    {
        var sourceViews = source.Views.ToDictionary(v => v.FullName, StringComparer.OrdinalIgnoreCase);
        var targetViews = target.Views.ToDictionary(v => v.FullName, StringComparer.OrdinalIgnoreCase);

        foreach (var name in targetViews.Keys.Except(sourceViews.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.View,
                ObjectName = name,
                Details = "View added"
            });
        }

        foreach (var name in sourceViews.Keys.Except(targetViews.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.View,
                ObjectName = name,
                Details = "View removed"
            });
        }

        foreach (var name in sourceViews.Keys.Intersect(targetViews.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var sv = sourceViews[name];
            var tv = targetViews[name];
            if (!string.Equals(sv.Definition?.Trim(), tv.Definition?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                result.Changes.Add(new SchemaChange
                {
                    ChangeType = ChangeType.Modified,
                    ObjectType = ObjectType.View,
                    ObjectName = name,
                    Details = "View definition changed",
                    SourceValue = sv.Definition,
                    TargetValue = tv.Definition
                });
            }
        }
    }

    private void CompareStoredProcedures(DatabaseSchema source, DatabaseSchema target, DiffResult result)
    {
        var sourceProcs = source.StoredProcedures.ToDictionary(p => p.FullName, StringComparer.OrdinalIgnoreCase);
        var targetProcs = target.StoredProcedures.ToDictionary(p => p.FullName, StringComparer.OrdinalIgnoreCase);

        foreach (var name in targetProcs.Keys.Except(sourceProcs.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Added,
                ObjectType = ObjectType.StoredProcedure,
                ObjectName = name,
                Details = "Stored procedure added"
            });
        }

        foreach (var name in sourceProcs.Keys.Except(targetProcs.Keys, StringComparer.OrdinalIgnoreCase))
        {
            result.Changes.Add(new SchemaChange
            {
                ChangeType = ChangeType.Removed,
                ObjectType = ObjectType.StoredProcedure,
                ObjectName = name,
                Details = "Stored procedure removed"
            });
        }

        foreach (var name in sourceProcs.Keys.Intersect(targetProcs.Keys, StringComparer.OrdinalIgnoreCase))
        {
            var sp = sourceProcs[name];
            var tp = targetProcs[name];
            if (!string.Equals(sp.Definition?.Trim(), tp.Definition?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                result.Changes.Add(new SchemaChange
                {
                    ChangeType = ChangeType.Modified,
                    ObjectType = ObjectType.StoredProcedure,
                    ObjectName = name,
                    Details = "Stored procedure definition changed",
                    SourceValue = sp.Definition,
                    TargetValue = tp.Definition
                });
            }
        }
    }
}
