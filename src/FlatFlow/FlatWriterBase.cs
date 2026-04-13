namespace FlatFlow;

/// <summary>
/// Abstract base class for source-generated typed flat-file writers.
/// Subclasses implement <see cref="Unmap"/> without reflection — AOT-safe.
/// </summary>
public abstract class FlatWriterBase<T> : IDisposable where T : new()
{
    private readonly RawFlatWriter _raw;
    private bool _disposed;

    protected FlatWriterBase(Stream stream, DelimitedSchema schema, WriterOptions? options = null)
        => _raw = new RawFlatWriter(stream, schema, options);

    protected FlatWriterBase(Stream stream, FixedLengthSchema schema, WriterOptions? options = null)
        => _raw = new RawFlatWriter(stream, schema, options);

    /// <summary>Converts <paramref name="instance"/> to a string array — one entry per non-ignored field.</summary>
    protected abstract string[] Unmap(T instance);

    public void Write(IEnumerable<T> items)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        foreach (var item in items)
            _raw.WriteRecord(Unmap(item));
    }

    public async Task WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _raw.WriteRecord(Unmap(item));
            await Task.Yield();
        }
    }

    public void Flush()
    {
        if (_disposed) throw new ObjectDisposedException(GetType().Name);
        _raw.Flush();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _raw.Dispose();
    }
}
