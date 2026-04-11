namespace FlatFlow;

public sealed class StringConverter : ITypeConverter<string>
{
    public int MaxFormattedLength => int.MaxValue / 2;

    public string Parse(ReadOnlySpan<char> span) => span.ToString();

    public int Format(string value, Span<char> destination)
    {
        value.AsSpan().CopyTo(destination);
        return value.Length;
    }
}
