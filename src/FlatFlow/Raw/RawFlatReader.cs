using System.Text;

namespace FlatFlow;

/// <summary>
/// Reads a flat file line-by-line and yields <see cref="RawRecord"/> values —
/// field spans with no type conversion applied.
/// Supports both <see cref="DelimitedSchema"/> and <see cref="FixedLengthSchema"/>.
/// </summary>
public sealed class RawFlatReader : IDisposable
{
    private readonly StreamReader _reader;
    private readonly DelimitedTokenizer? _delimitedTokenizer;
    private readonly FixedLengthTokenizer? _fixedTokenizer;
    private readonly ReaderOptions _opts;
    private readonly string? _commentPrefix;   // resolved once in constructor
    private readonly bool _hasHeader;          // resolved once in constructor
    private readonly List<FlatFlowError> _errors = new();
    private bool _disposed;

    public RawFlatReader(Stream stream, DelimitedSchema schema,
        ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _reader = new StreamReader(stream, _opts.Encoding, _opts.DetectBom,
            _opts.BufferSize, leaveOpen: false);
        _delimitedTokenizer = new DelimitedTokenizer(schema.Delimiter, schema.QuoteChar);
        _commentPrefix = _opts.CommentPrefix ?? schema.CommentPrefix;
        _hasHeader = schema.HasHeader;
    }

    public RawFlatReader(Stream stream, FixedLengthSchema schema,
        ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _reader = new StreamReader(stream, _opts.Encoding, _opts.DetectBom,
            _opts.BufferSize, leaveOpen: false);
        _fixedTokenizer = new FixedLengthTokenizer(schema);
        _commentPrefix = _opts.CommentPrefix;
        _hasHeader = false;
    }

    /// <summary>Errors collected when <see cref="ReaderOptions.OnError"/> returns Collect.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    /// <summary>
    /// Enumerates the file line-by-line and yields parsed <see cref="RawRecord"/> instances.
    /// Call <see cref="Errors"/> after iteration to inspect collected errors.
    /// </summary>
    public IEnumerable<RawRecord> Read()
    {
        long lineNumber = 0;
        long recordIndex = 0;
        bool headerSkipped = false;

        string? line;
        while ((line = _reader.ReadLine()) is not null)
        {
            lineNumber++;

            if (line.Length == 0) continue;

            if (_commentPrefix is not null && line.StartsWith(_commentPrefix, StringComparison.Ordinal))
                continue;

            if (!headerSkipped && _hasHeader)
            {
                headerSkipped = true;
                continue;
            }

            RawRecord record;
            try
            {
                record = _delimitedTokenizer is not null
                    ? _delimitedTokenizer.Tokenize(line.AsSpan())
                    : _fixedTokenizer!.Tokenize(line.AsSpan());
            }
            catch (Exception ex)
            {
                var error = new FlatFlowError(
                    lineNumber: lineNumber,
                    category: ErrorCategory.Parse,
                    message: ex.Message,
                    rawLine: line,
                    recordIndex: recordIndex,
                    innerException: ex);

                var action = _opts.OnError?.Invoke(error) ?? ErrorAction.Throw;
                if (action == ErrorAction.Throw)
                    throw new FlatFlowException(error);
                if (action == ErrorAction.Collect)
                    _errors.Add(error);
                continue;
            }

            recordIndex++;
            yield return record;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _reader.Dispose();
    }
}
