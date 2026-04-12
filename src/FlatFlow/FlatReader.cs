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
        if (_disposed) throw new ObjectDisposedException(nameof(FlatReader<T>));
        foreach (var raw in _raw.Read())
        {
            if (TryMap(raw, out var mapped, out var error))
            {
                yield return mapped;
            }
            else
            {
                var action = _opts.OnError?.Invoke(error!) ?? ErrorAction.Throw;
                if (action == ErrorAction.Throw)
                    throw new FlatFlowException(error!);
                if (action == ErrorAction.Collect)
                    _errors.Add(error!);
                // Skip: do nothing
            }
        }
    }

    private bool TryMap(RawRecord record, out T result, out FlatFlowError? error)
    {
        error = null;
        result = default!;
        try
        {
            result = _mapper.Map(record);
            return true;
        }
        catch (Exception ex)
        {
            error = new FlatFlowError(
                lineNumber:  0,
                category:    ErrorCategory.Conversion,
                message:     ex.Message,
                rawLine:     string.Empty,
                recordType:  typeof(T).Name,
                innerException: ex);
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _raw.Dispose();
    }
}
