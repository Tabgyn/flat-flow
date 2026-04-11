using System.Globalization;

namespace FlatFlow;

#if NET6_0_OR_GREATER
public sealed class TimeOnlyConverter : ITypeConverter<TimeOnly>
{
    private readonly string? _format;
    public TimeOnlyConverter(string? format = null) => _format = format;
    public int MaxFormattedLength => 16;

    public TimeOnly Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? TimeOnly.Parse(s, CultureInfo.InvariantCulture)
            : TimeOnly.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(TimeOnly value, Span<char> destination)
    {
        value.TryFormat(destination, out int written, _format ?? "HH:mm:ss.fffffff",
            CultureInfo.InvariantCulture);
        return written;
    }
}
#endif
