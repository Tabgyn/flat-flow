namespace FlatFlow;

public sealed class SingleConverter : ITypeConverter<float>
{
    public int MaxFormattedLength => 16;

    public float Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return float.Parse(span, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return float.Parse(span.ToString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(float value, Span<char> destination)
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
