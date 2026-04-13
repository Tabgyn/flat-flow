namespace FlatFlow.Attributes;

public enum RecordAlignment { Left, Right }

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class FieldAttribute : Attribute
{
    public FieldAttribute(int index) => Index = index;

    /// <summary>1-based field position.</summary>
    public int Index { get; }

    // Fixed-length only
    public int Width { get; set; }
    public RecordAlignment Align { get; set; } = RecordAlignment.Left;
    public char Padding { get; set; } = ' ';
}
