namespace FlatFlow.Mapping;

internal sealed class FieldConverter<TField> : IFieldConverter
{
    private readonly ITypeConverter<TField> _inner;

    public FieldConverter(ITypeConverter<TField> inner) => _inner = inner;

    public object? Parse(ReadOnlySpan<char> span) => _inner.Parse(span);

    public string Format(object? value)
    {
        if (value is null)
            throw new ArgumentNullException(nameof(value),
                $"Cannot format null value as {typeof(TField).Name}.");

        const int StackAllocThreshold = 512;
        int maxLen = _inner.MaxFormattedLength;
        if (maxLen <= StackAllocThreshold)
        {
            Span<char> buf = stackalloc char[maxLen];
            int written = _inner.Format((TField)value, buf);
            return new string(buf[..written]);
        }
        else
        {
            // Heap fallback for types with large/unbounded MaxFormattedLength (e.g. string)
            var buf = new char[maxLen];
            int written = _inner.Format((TField)value, buf);
            return new string(buf, 0, written);
        }
    }

    public int MaxFormattedLength => _inner.MaxFormattedLength;
}
