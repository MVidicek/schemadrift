namespace SchemaDrift.Core.Models;

public class Column
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsNullable { get; set; }
    public string? DefaultValue { get; set; }
    public int? MaxLength { get; set; }
    public int? Precision { get; set; }
    public int? Scale { get; set; }
    public int OrdinalPosition { get; set; }

    public string FullDataType
    {
        get
        {
            if (MaxLength.HasValue && MaxLength.Value > 0)
                return $"{DataType}({MaxLength.Value})";
            if (Precision.HasValue && Scale.HasValue)
                return $"{DataType}({Precision.Value},{Scale.Value})";
            if (Precision.HasValue)
                return $"{DataType}({Precision.Value})";
            return DataType;
        }
    }

    public override string ToString() => $"{Name} {FullDataType}{(IsNullable ? " NULL" : " NOT NULL")}";
}
