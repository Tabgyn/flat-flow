using System.Reflection;
using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

public interface IHierarchicalWriter
{
    void Write<T>(T record) where T : new();
    /// <summary>Marks the start of a group section. Groups are implicit in write order — this call is for API symmetry.</summary>
    void BeginGroup();
    /// <summary>Marks the end of a group section. Groups are implicit in write order — this call is for API symmetry.</summary>
    void EndGroup();
}

/// <summary>
/// Writes multi-record-type flat files via a callback API.
/// The caller retains ownership of the stream; <see cref="Dispose"/> does not close it.
/// </summary>
public sealed class HierarchicalFlatWriter : IDisposable
{
    private readonly Stream _stream;
    private readonly WriterOptions _writerOptions;
    private bool _disposed;

    public HierarchicalFlatWriter(Stream stream, FileLayoutDefinition layout,
        WriterOptions? writerOptions = null)
    {
        _stream        = stream;
        _writerOptions = writerOptions ?? WriterOptions.Default;
        _ = layout; // reserved for future write-order / cardinality validation
    }

    public void Write(Action<IHierarchicalWriter> callback)
    {
        var ctx = new WriterContext(_stream, _writerOptions);
        callback(ctx);
        ctx.Flush();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    private sealed class WriterContext : IHierarchicalWriter
    {
        private readonly Stream _stream;
        private readonly WriterOptions _opts;
        private readonly Dictionary<Type, (object Schema, object Mapper)> _cache = new();

        internal WriterContext(Stream stream, WriterOptions opts)
        {
            _stream = stream;
            _opts   = opts;
        }

        public void Write<T>(T record) where T : new()
        {
            var (schema, mapper) = GetOrBuild<T>();
            var typedMapper = (CompiledMapper<T>)mapper;
            string[] fields = typedMapper.Unmap(record);

            using var rawWriter = schema is DelimitedSchema ds
                ? new RawFlatWriter(_stream, ds, _opts, leaveOpen: true)
                : new RawFlatWriter(_stream, (FixedLengthSchema)schema, _opts, leaveOpen: true);
            rawWriter.WriteRecord(fields);
            rawWriter.Flush(); // explicit flush before StreamWriter is disposed
        }

        public void BeginGroup() { }
        public void EndGroup()   { }

        internal void Flush() => _stream.Flush();

        private (object Schema, object Mapper) GetOrBuild<T>() where T : new()
        {
            var type = typeof(T);
            if (_cache.TryGetValue(type, out var cached)) return cached;

            object schema;
            object mapper;
            if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
            {
                var s = AttributeSchemaBuilder.BuildDelimited<T>();
                schema = s;
                mapper = ReflectionMapperBuilder.Build<T>(s);
            }
            else if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
            {
                var s = AttributeSchemaBuilder.BuildFixedLength<T>();
                schema = s;
                mapper = ReflectionMapperBuilder.Build<T>(s);
            }
            else
            {
                throw new FlatFlowException(
                    $"Type '{type.Name}' has no record attribute. Annotate with [DelimitedRecord] or [FixedLengthRecord].");
            }

            _cache[type] = (schema, mapper);
            return (schema, mapper);
        }
    }
}
