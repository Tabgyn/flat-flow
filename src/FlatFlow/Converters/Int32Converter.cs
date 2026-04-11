namespace FlatFlow;

public sealed class Int32Converter : ITypeConverter<int>
{
    public int MaxFormattedLength => 11;

    public int Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return int.Parse(span, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return int.Parse(span.ToString(), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(int value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written,
            provider: System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
