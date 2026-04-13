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

    /// <summary>Parses a raw record and returns the typed instance.</summary>
    internal T Map(RawRecord record) => _mapper.Map(record);
}
