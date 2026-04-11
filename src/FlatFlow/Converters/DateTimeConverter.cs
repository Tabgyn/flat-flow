using System.Globalization;

namespace FlatFlow;

public sealed class DateTimeConverter : ITypeConverter<DateTime>
{
    private readonly string? _format;

    public DateTimeConverter(string? format = null) => _format = format;

    public int MaxFormattedLength => 28;

    public DateTime Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? DateTime.Parse(s, CultureInfo.InvariantCulture)
            : DateTime.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(DateTime value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, _format ?? "O",
            CultureInfo.InvariantCulture);
        return written;
#else
        var s = _format is null
            ? value.ToString("O", CultureInfo.InvariantCulture)
            : value.ToString(_format, CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
