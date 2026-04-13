using System.Reflection;
using FlatFlow.Attributes;
using FlatFlow.Mapping;

namespace FlatFlow;

/// <summary>
/// Writes typed instances of <typeparamref name="T"/> to a flat file.
/// Not thread-safe — create one instance per write operation.
/// </summary>
public sealed class FlatWriter<T> : IDisposable where T : new()
{
    private readonly RawFlatWriter _raw;
    private readonly CompiledMapper<T> _mapper;
    private bool _disposed;

    public FlatWriter(Stream stream, DelimitedSchema schema, WriterOptions? options = null)
    {
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    public FlatWriter(Stream stream, FixedLengthSchema schema, WriterOptions? options = null)
    {
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    /// <summary>
    /// Constructs a writer using the schema derived from attributes on <typeparamref name="T"/>.
    /// <typeparamref name="T"/> must carry <see cref="DelimitedRecordAttribute"/> or
    /// <see cref="FixedLengthRecordAttribute"/>.
    /// </summary>
    public FlatWriter(Stream stream, WriterOptions? options = null)
    {
        var type = typeof(T);

        if (type.GetCustomAttribute<DelimitedRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildDelimited<T>();
            _raw    = new RawFlatWriter(stream, schema, options);
            _mapper = ReflectionMapperBuilder.Build<T>(schema);
            return;
        }

        if (type.GetCustomAttribute<FixedLengthRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildFixedLength<T>();
            _raw    = new RawFlatWriter(stream, schema, options);
            _mapper = ReflectionMapperBuilder.Build<T>(schema);
            return;
        }

        throw new FlatFlowException(
            $"Type '{type.Name}' carries neither [DelimitedRecordAttribute] nor [FixedLengthRecordAttribute]. " +
            $"Annotate the class or pass a schema explicitly.");
    }

    /// <summary>Writes all records in <paramref name="items"/>.</summary>
    public void Write(IEnumerable<T> items)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatWriter<T>));
        foreach (var item in items)
            _raw.WriteRecord(_mapper.Unmap(item));
    }

    /// <summary>Async variant of <see cref="Write"/>.</summary>
    public async Task WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatWriter<T>));
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _raw.WriteRecord(_mapper.Unmap(item));
            await Task.Yield();
        }
    }

    public void Flush()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatWriter<T>));
        _raw.Flush();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _raw.Dispose();
    }
}
