namespace FlatFlow;

public sealed class DecimalConverter : ITypeConverter<decimal>
{
    public int MaxFormattedLength => 31;

    public decimal Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return decimal.Parse(span, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return decimal.Parse(span.ToString(), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(decimal value, Span<char> destination)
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
