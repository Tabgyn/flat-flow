namespace FlatFlow;

public sealed class Int64Converter : ITypeConverter<long>
{
    public int MaxFormattedLength => 20;

    public long Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return long.Parse(span, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return long.Parse(span.ToString(), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(long value, Span<char> destination)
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
