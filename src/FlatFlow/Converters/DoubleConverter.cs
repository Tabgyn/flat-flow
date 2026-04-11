namespace FlatFlow;

public sealed class DoubleConverter : ITypeConverter<double>
{
    public int MaxFormattedLength => 32;

    public double Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return double.Parse(span, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return double.Parse(span.ToString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(double value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, "G",
            System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
