namespace FlatFlow;

/// <summary>
/// Abstract base class for source-generated typed flat-file readers.
/// Subclasses implement <see cref="Map"/> without reflection — AOT-safe.
/// </summary>
public abstract class FlatReaderBase<T> : IDisposable where T : new()
{
    private readonly RawFlatReader _raw;
    private readonly ReaderOptions _opts;
    private readonly List<FlatFlowError> _errors = new();
    private bool _disposed;

    protected FlatReaderBase(Stream stream, DelimitedSchema schema, ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _raw  = new RawFlatReader(stream, schema, _opts);
    }

    protected FlatReaderBase(Stream stream, FixedLengthSchema schema, ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _raw  = new RawFlatReader(stream, schema, _opts);
    }

    /// <summary>Errors collected when <see cref="ReaderOptions.OnError"/> returns Collect.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    /// <summary>Maps one <see cref="RawRecord"/> to <typeparamref name="T"/>.</summary>
    protected abstract T Map(RawRecord record);

    public IEnumerable<T> Read()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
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
                if (action == ErrorAction.Throw)  throw new FlatFlowException(error);
                if (action == ErrorAction.Collect) _errors.Add(error);
            }
        }
    }

    public IEnumerable<FlatFlowResult<T>> ReadResults()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        if (_opts.OnError is not null)
            throw new InvalidOperationException(
                "ReadResults() cannot be used together with ReaderOptions.OnError.");
        foreach (var raw in _raw.Read())
        {
            T? mapped = TryMap(raw, out var error);
            yield return mapped is not null
                ? FlatFlowResult<T>.Ok(mapped)
                : FlatFlowResult<T>.Fail(error!);
        }
    }

    public async IAsyncEnumerable<T> ReadAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        foreach (var item in Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return item;
            await Task.Yield();
        }
    }

    public async IAsyncEnumerable<FlatFlowResult<T>> ReadResultsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        if (_opts.OnError is not null)
            throw new InvalidOperationException(
                "ReadResults() cannot be used together with ReaderOptions.OnError.");
        foreach (var result in ReadResults())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return result;
            await Task.Yield();
        }
    }

    private T? TryMap(RawRecord record, out FlatFlowError? error)
    {
        error = null;
        try { return Map(record); }
        catch (Exception ex)
        {
            error = new FlatFlowError(
                lineNumber: 0, category: ErrorCategory.Conversion,
                message: ex.Message, rawLine: string.Empty,
                recordType: typeof(T).Name, innerException: ex);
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
