namespace FlatFlow;

/// <summary>
/// Holds the field offsets and lengths for one parsed record.
/// All <see cref="GetField"/> calls return slices of the original buffer — no allocation.
/// </summary>
public ref struct RawRecord
{
    private readonly ReadOnlySpan<char> _buffer;
    private readonly (int Start, int Length)[] _fields;

    internal RawRecord(ReadOnlySpan<char> buffer, (int Start, int Length)[] fields, int fieldCount)
    {
        _buffer = buffer;
        _fields = fields;
        FieldCount = fieldCount;
    }

    public int FieldCount { get; }

    public ReadOnlySpan<char> GetField(int index)
    {
        if ((uint)index >= (uint)FieldCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        var (start, length) = _fields[index];
        return _buffer.Slice(start, length);
    }
}
