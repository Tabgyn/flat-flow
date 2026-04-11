namespace FlatFlow;

/// <summary>
/// Immutable description of one field in a flat file schema.
/// </summary>
public sealed class FieldDescriptor
{
    internal FieldDescriptor(
        int index,
        string name,
        Type fieldType,
        bool isIgnored,
        object? converter,
        int width = 0,
        int offset = 0,
        Alignment alignment = Alignment.Left,
        char paddingChar = ' ')
    {
        Index = index;
        Name = name;
        FieldType = fieldType;
        IsIgnored = isIgnored;
        Converter = converter;
        Width = width;
        Offset = offset;
        Alignment = alignment;
        PaddingChar = paddingChar;
    }

    public int Index { get; }
    public string Name { get; }
    public Type FieldType { get; }
    public bool IsIgnored { get; }
    public object? Converter { get; }
    public int Width { get; }
    public int Offset { get; }
    public Alignment Alignment { get; }
    public char PaddingChar { get; }
}
