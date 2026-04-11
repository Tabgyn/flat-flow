namespace FlatFlow;

public sealed class CharConverter : ITypeConverter<char>
{
    public int MaxFormattedLength => 1;

    public char Parse(ReadOnlySpan<char> span)
    {
        if (span.Length == 1) return span[0];
        throw new FormatException($"Cannot convert '{span.ToString()}' to Char. Expected exactly one character.");
    }

    public int Format(char value, Span<char> destination)
    {
        destination[0] = value;
        return 1;
    }
}
