namespace FlatFlow;

public sealed class GuidConverter : ITypeConverter<Guid>
{
    public int MaxFormattedLength => 36;

    public Guid Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return Guid.Parse(span);
#else
        return Guid.Parse(span.ToString());
#endif
    }

    public int Format(Guid value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, "D");
        return written;
#else
        var s = value.ToString("D");
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
