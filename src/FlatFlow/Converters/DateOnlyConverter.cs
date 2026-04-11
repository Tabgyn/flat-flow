using System.Globalization;

namespace FlatFlow;

#if NET6_0_OR_GREATER
public sealed class DateOnlyConverter : ITypeConverter<DateOnly>
{
    private readonly string? _format;
    public DateOnlyConverter(string? format = null) => _format = format;
    public int MaxFormattedLength => 10;

    public DateOnly Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? DateOnly.Parse(s, CultureInfo.InvariantCulture)
            : DateOnly.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(DateOnly value, Span<char> destination)
    {
        value.TryFormat(destination, out int written, _format ?? "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        return written;
    }
}
#endif
