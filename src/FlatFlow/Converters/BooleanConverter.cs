namespace FlatFlow;

public sealed class BooleanConverter : ITypeConverter<bool>
{
    public int MaxFormattedLength => 5;

    public bool Parse(ReadOnlySpan<char> span)
    {
        if (span.Equals("true".AsSpan(),  StringComparison.OrdinalIgnoreCase)) return true;
        if (span.Equals("false".AsSpan(), StringComparison.OrdinalIgnoreCase)) return false;
        throw new FormatException($"Cannot convert '{span.ToString()}' to Boolean. Expected 'true' or 'false'.");
    }

    public int Format(bool value, Span<char> destination)
    {
        var s = value ? "True" : "False";
        s.AsSpan().CopyTo(destination);
        return s.Length;
    }
}
