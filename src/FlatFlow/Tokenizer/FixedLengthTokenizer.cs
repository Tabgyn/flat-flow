namespace FlatFlow;

/// <summary>
/// Splits a fixed-length line into field spans using offset + width from <see cref="FixedLengthSchema"/>.
/// All returned spans are slices of the caller's buffer — zero allocation per <see cref="Tokenize"/> call.
/// </summary>
public sealed class FixedLengthTokenizer
{
    private readonly FixedLengthSchema _schema;
    private readonly (int Start, int Length)[] _index;

    public FixedLengthTokenizer(FixedLengthSchema schema)
    {
        _schema = schema;
        var fields = schema.Fields;
        _index = new (int, int)[fields.Count];
        for (int i = 0; i < fields.Count; i++)
            _index[i] = (fields[i].Offset, fields[i].Width);
    }

    /// <summary>
    /// Slices <paramref name="line"/> into a <see cref="RawRecord"/> using schema offsets.
    /// The returned record borrows from the caller's buffer — do not mutate the buffer
    /// while the record is in use.
    /// </summary>
    public RawRecord Tokenize(ReadOnlySpan<char> line)
    {
        if (line.Length < _schema.RecordWidth)
            throw new FlatFlowException(
                $"Line is {line.Length} characters wide but schema expects width {_schema.RecordWidth}. " +
                "Ensure the record width matches the schema.");

        return new RawRecord(line, _index, _index.Length);
    }

    /// <summary>
    /// Strips padding from a fixed-length field span without allocation.
    /// </summary>
    public static ReadOnlySpan<char> StripPadding(
        ReadOnlySpan<char> span, Alignment alignment, char paddingChar)
    {
        return alignment switch
        {
            Alignment.Left  => span.TrimEnd(paddingChar),
            Alignment.Right => span.TrimStart(paddingChar),
            _ => throw new ArgumentOutOfRangeException(nameof(alignment)),
        };
    }
}
