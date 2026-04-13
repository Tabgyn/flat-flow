using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

/// <summary>
/// Describes one record type within a <see cref="FileLayoutDefinition"/>.
/// </summary>
public sealed class RecordLayoutNode<T> : ILayoutNode where T : new()
{
    private readonly LineIdentifier _identifier;
    internal readonly object _schema;        // DelimitedSchema or FixedLengthSchema
    internal readonly CompiledMapper<T> _mapper;

    internal RecordLayoutNode(
        Cardinality cardinality,
        LineIdentifier identifier,
        object schema,
        CompiledMapper<T> mapper)
    {
        Cardinality = cardinality;
        _identifier = identifier;
        _schema     = schema;
        _mapper     = mapper;
    }

    public Cardinality Cardinality { get; }
    public Type RecordType => typeof(T);

    /// <summary>Returns true if <paramref name="line"/> belongs to this record type.</summary>
    public bool Identify(ReadOnlySpan<char> line) => _identifier(line);

    /// <summary>
    /// Wrapper for <see cref="Identify"/> that accepts a <see cref="string"/>.
    /// Needed for reflection-based dispatch (Func&lt;ReadOnlySpan&lt;char&gt;, bool&gt; is not
    /// valid as a generic type argument on netstandard2.1).
    /// </summary>
    internal bool IdentifyString(string line) => Identify(line.AsSpan());

    /// <summary>Parses a raw record and returns the typed instance.</summary>
    internal T Map(RawRecord record) => _mapper.Map(record);

    /// <summary>
    /// Tokenizes <paramref name="rawLine"/> using the node's schema and returns the typed instance.
    /// </summary>
    internal T MapLine(string rawLine)
    {
        RawRecord record;
        if (_schema is DelimitedSchema ds)
        {
            var tokenizer = new DelimitedTokenizer(ds.Delimiter, ds.QuoteChar);
            record = tokenizer.Tokenize(rawLine.AsSpan());
        }
        else
        {
            var fs = (FixedLengthSchema)_schema;
            var tokenizer = new FixedLengthTokenizer(fs);
            record = tokenizer.Tokenize(rawLine.AsSpan());
        }
        return Map(record);
    }
}
