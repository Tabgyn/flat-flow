namespace FlatFlow.Mapping;

public sealed class FieldConverter<TField> : IFieldConverter
{
    private readonly ITypeConverter<TField> _inner;

    public FieldConverter(ITypeConverter<TField> inner) => _inner = inner;

    public object? Parse(ReadOnlySpan<char> span) => _inner.Parse(span);

    public string Format(object? value)
    {
        Span<char> buf = stackalloc char[_inner.MaxFormattedLength];
        int written = _inner.Format((TField)value!, buf);
        return new string(buf[..written]);
    }

    public int MaxFormattedLength => _inner.MaxFormattedLength;
}
