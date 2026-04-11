namespace FlatFlow;

/// <summary>
/// Holds the field offsets and lengths for one parsed record.
/// All <see cref="GetField"/> calls return slices of the owned buffer.
/// </summary>
public readonly struct RawRecord
{
    private readonly char[] _buffer;
    private readonly (int Start, int Length)[] _fields;

    internal RawRecord(char[] buffer, (int Start, int Length)[] fields, int fieldCount)
    {
        _buffer = buffer;
        _fields = fields;
        FieldCount = fieldCount;
    }

    public int FieldCount { get; }

    public ReadOnlySpan<char> GetField(int index)
    {
        if ((uint)index >= (uint)FieldCount)
            throw new ArgumentOutOfRangeException(nameof(index), index,
                $"Index must be in [0, {FieldCount}).");
        var (start, length) = _fields[index];
        return _buffer.AsSpan(start, length);
    }
}
