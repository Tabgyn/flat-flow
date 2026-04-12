using FlatFlow.Mapping;

namespace FlatFlow;

/// <summary>
/// Reads a flat file and maps each record to an instance of <typeparamref name="T"/>.
/// Not thread-safe — create one instance per read operation.
/// </summary>
public sealed class FlatReader<T> : IDisposable where T : new()
{
    private readonly RawFlatReader _raw;
    private readonly CompiledMapper<T> _mapper;
    private readonly ReaderOptions _opts;
    private readonly List<FlatFlowError> _errors = new();
    private bool _disposed;

    public FlatReader(Stream stream, DelimitedSchema schema, ReaderOptions? options = null)
    {
        _opts   = options ?? ReaderOptions.Default;
        _raw    = new RawFlatReader(stream, schema, _opts);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    public FlatReader(Stream stream, FixedLengthSchema schema, ReaderOptions? options = null)
    {
        _opts   = options ?? ReaderOptions.Default;
        _raw    = new RawFlatReader(stream, schema, _opts);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    /// <summary>Errors collected when <see cref="ReaderOptions.OnError"/> returns Collect.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    /// <summary>
    /// Reads all records, mapping each to <typeparamref name="T"/>.
    /// Errors are handled per <see cref="ReaderOptions.OnError"/> (default: throw).
    /// </summary>
    public IEnumerable<T> Read()
    {
        foreach (var raw in _raw.Read())
        {
            T? mapped = TryMap(raw, out var error);
            if (mapped is not null)
            {
                yield return mapped;
            }
            else if (error is not null)
            {
                var action = _opts.OnError?.Invoke(error) ?? ErrorAction.Throw;
                if (action == ErrorAction.Throw)
                    throw new FlatFlowException(error);
                if (action == ErrorAction.Collect)
                    _errors.Add(error);
                // Skip: do nothing
            }
        }
    }

    private T? TryMap(RawRecord record, out FlatFlowError? error)
    {
        error = null;
        try
        {
            return _mapper.Map(record);
        }
        catch (Exception ex)
        {
            error = new FlatFlowError(
                lineNumber:     0,
                category:       ErrorCategory.Conversion,
                message:        ex.Message,
                rawLine:        string.Empty,
                recordType:     typeof(T).Name,
                innerException: ex);
            return default;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _raw.Dispose();
    }
}
