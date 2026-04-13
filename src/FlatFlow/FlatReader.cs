using System.Reflection;
using FlatFlow.Attributes;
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

    /// <summary>
    /// Constructs a reader using the schema derived from attributes on <typeparamref name="T"/>.
    /// <typeparamref name="T"/> must carry <see cref="DelimitedRecordAttribute"/> or
    /// <see cref="FixedLengthRecordAttribute"/>.
    /// </summary>
    public FlatReader(Stream stream, ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        var type = typeof(T);

        if (type.GetCustomAttribute<DelimitedRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildDelimited<T>();
            _raw    = new RawFlatReader(stream, schema, _opts);
            _mapper = ReflectionMapperBuilder.Build<T>(schema);
            return;
        }

        if (type.GetCustomAttribute<FixedLengthRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildFixedLength<T>();
            _raw    = new RawFlatReader(stream, schema, _opts);
            _mapper = ReflectionMapperBuilder.Build<T>(schema);
            return;
        }

        throw new FlatFlowException(
            $"Type '{type.Name}' carries neither [DelimitedRecordAttribute] nor [FixedLengthRecordAttribute]. " +
            $"Annotate the class or pass a schema explicitly.");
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

    /// <summary>
    /// Unified per-record result stream — every record is a <see cref="FlatFlowResult{T}"/>.
    /// Never throws on record-level errors. Schema-level errors still throw before iteration begins.
    /// Cannot be used together with <see cref="ReaderOptions.OnError"/>.
    /// </summary>
    public IEnumerable<FlatFlowResult<T>> ReadResults()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatReader<T>));
        if (_opts.OnError is not null)
            throw new InvalidOperationException(
                "ReadResults() cannot be used together with ReaderOptions.OnError. " +
                "The result stream is the error channel — remove OnError from ReaderOptions.");

        foreach (var raw in _raw.Read())
        {
            if (TryMap(raw, out var mapped, out var error))
                yield return FlatFlowResult<T>.Ok(mapped);
            else
                yield return FlatFlowResult<T>.Fail(error!);
        }
    }

    /// <summary>Async variant of <see cref="ReadResults()"/>.</summary>
    public async IAsyncEnumerable<FlatFlowResult<T>> ReadResultsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatReader<T>));
        if (_opts.OnError is not null)
            throw new InvalidOperationException(
                "ReadResultsAsync() cannot be used together with ReaderOptions.OnError.");

        foreach (var result in ReadResults())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return result;
            await Task.Yield(); // allow cooperative cancellation between records
        }
    }

    /// <summary>
    /// Async variant of <see cref="Read()"/>. Parsing is synchronous; only buffer I/O yields.
    /// </summary>
    public async IAsyncEnumerable<T> ReadAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(FlatReader<T>));
        foreach (var item in Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return item;
            await Task.Yield();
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
