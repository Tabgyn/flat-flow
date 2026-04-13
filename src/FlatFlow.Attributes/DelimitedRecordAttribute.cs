namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class DelimitedRecordAttribute : Attribute
{
    public DelimitedRecordAttribute(char delimiter = ',')
    {
        Delimiter = delimiter;
    }

    public char Delimiter { get; }
    public char QuoteChar { get; set; } = '"';
    public bool TrimWhitespace { get; set; } = true;
    public string? CommentPrefix { get; set; }
}
