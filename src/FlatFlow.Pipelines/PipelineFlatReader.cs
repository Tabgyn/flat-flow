using System.Buffers;
using System.IO.Pipelines;
using System.Reflection;
using System.Text;
using FlatFlow.Mapping;

namespace FlatFlow.Pipelines;

public sealed class PipelineFlatReader<T> : IDisposable where T : new()
{
    private readonly PipeReader _pipe;
    private readonly DelimitedTokenizer? _delimitedTokenizer;
    private readonly FixedLengthTokenizer? _fixedTokenizer;
    private readonly CompiledMapper<T> _mapper;
    private readonly ReaderOptions _opts;
    private readonly bool _hasHeader;
    private readonly string? _commentPrefix;
    private readonly Encoding _encoding;
    private readonly List<FlatFlowError> _errors = new();
    private bool _disposed;

    public PipelineFlatReader(PipeReader pipe, DelimitedSchema schema,
        ReaderOptions? options = null)
    {
        _pipe               = pipe;
        _opts               = options ?? ReaderOptions.Default;
        _encoding           = _opts.Encoding;
        _delimitedTokenizer = new DelimitedTokenizer(schema.Delimiter, schema.QuoteChar);
        _hasHeader          = schema.HasHeader;
        _commentPrefix      = _opts.CommentPrefix ?? schema.CommentPrefix;
        _mapper             = ReflectionMapperBuilder.Build<T>(schema);
    }

    public PipelineFlatReader(PipeReader pipe, FixedLengthSchema schema,
        ReaderOptions? options = null)
    {
        _pipe           = pipe;
        _opts           = options ?? ReaderOptions.Default;
        _encoding       = _opts.Encoding;
        _fixedTokenizer = new FixedLengthTokenizer(schema);
        _hasHeader      = false;
        _mapper         = ReflectionMapperBuilder.Build<T>(schema);
    }

    public PipelineFlatReader(PipeReader pipe, ReaderOptions? options = null)
    {
        _pipe     = pipe;
        _opts     = options ?? ReaderOptions.Default;
        _encoding = _opts.Encoding;
        _mapper   = null!;

        var type = typeof(T);
        if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildDelimited<T>();
            _delimitedTokenizer = new DelimitedTokenizer(schema.Delimiter, schema.QuoteChar);
            _hasHeader          = schema.HasHeader;
            _commentPrefix      = _opts.CommentPrefix ?? schema.CommentPrefix;
            _mapper             = ReflectionMapperBuilder.Build<T>(schema);
        }
        else if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
        {
            var schema = AttributeSchemaBuilder.BuildFixedLength<T>();
            _fixedTokenizer = new FixedLengthTokenizer(schema);
            _mapper         = ReflectionMapperBuilder.Build<T>(schema);
        }
        else
        {
            throw new FlatFlowException(
                $"Type '{type.Name}' carries neither [DelimitedRecordAttribute] nor [FixedLengthRecordAttribute]. " +
                $"Annotate the class or pass a schema explicitly.");
        }
    }

    public IReadOnlyList<FlatFlowError> Errors => _errors;

    public async IAsyncEnumerable<T> ReadAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PipelineFlatReader<T>));

        bool headerSkipped = false;
        long lineNumber    = 0;
        char[] charBuf = ArrayPool<char>.Shared.Rent(4096);

        try
        {
            while (true)
            {
                var readResult = await _pipe.ReadAsync(cancellationToken);
                var buffer = readResult.Buffer;

                while (TryReadLine(ref buffer, out var lineSeq))
                {
                    lineNumber++;
                    int charCount = DecodeSequence(lineSeq, charBuf, ref charBuf);
                    if (charCount == 0) continue;

                    var span = charBuf.AsSpan(0, charCount);

                    if (_commentPrefix is not null &&
                        span.StartsWith(_commentPrefix.AsSpan(), StringComparison.Ordinal))
                        continue;

                    if (!headerSkipped && _hasHeader) { headerSkipped = true; continue; }

                    T? mapped = TryTokenizeAndMap(span, lineNumber, out var error);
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

                _pipe.AdvanceTo(buffer.Start, buffer.End);

                if (readResult.IsCompleted) break;
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(charBuf);
            await _pipe.CompleteAsync();
        }
    }

    public async IAsyncEnumerable<FlatFlowResult<T>> ReadResultsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PipelineFlatReader<T>));

        if (_opts.OnError is not null)
            throw new InvalidOperationException(
                "ReadResultsAsync() cannot be used together with ReaderOptions.OnError.");

        bool headerSkipped = false;
        long lineNumber    = 0;
        char[] charBuf = ArrayPool<char>.Shared.Rent(4096);

        try
        {
            while (true)
            {
                var readResult = await _pipe.ReadAsync(cancellationToken);
                var buffer = readResult.Buffer;

                while (TryReadLine(ref buffer, out var lineSeq))
                {
                    lineNumber++;
                    int charCount = DecodeSequence(lineSeq, charBuf, ref charBuf);
                    if (charCount == 0) continue;

                    var span = charBuf.AsSpan(0, charCount);

                    if (_commentPrefix is not null &&
                        span.StartsWith(_commentPrefix.AsSpan(), StringComparison.Ordinal))
                        continue;

                    if (!headerSkipped && _hasHeader) { headerSkipped = true; continue; }

                    T? mapped = TryTokenizeAndMap(span, lineNumber, out var error);
                    yield return mapped is not null
                        ? FlatFlowResult<T>.Ok(mapped)
                        : FlatFlowResult<T>.Fail(error!);
                }

                _pipe.AdvanceTo(buffer.Start, buffer.End);
                if (readResult.IsCompleted) break;
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(charBuf);
            await _pipe.CompleteAsync();
        }
    }

    private static bool TryReadLine(ref ReadOnlySequence<byte> buffer,
        out ReadOnlySequence<byte> line)
    {
        var reader = new SequenceReader<byte>(buffer);
        if (reader.TryReadTo(out line, (byte)'\n', advancePastDelimiter: true))
        {
            buffer = buffer.Slice(reader.Position);
            return true;
        }
        line = default;
        return false;
    }

    private int DecodeSequence(ReadOnlySequence<byte> seq, char[] buf, ref char[] bufRef)
    {
        long byteLen = seq.Length;
        int maxChars = _encoding.GetMaxCharCount((int)byteLen);
        if (maxChars > buf.Length)
        {
            ArrayPool<char>.Shared.Return(buf);
            bufRef = ArrayPool<char>.Shared.Rent(maxChars);
            buf = bufRef;
        }

        if (seq.IsSingleSegment)
            return _encoding.GetChars(seq.FirstSpan, buf.AsSpan());

        byte[] tempBytes = ArrayPool<byte>.Shared.Rent((int)byteLen);
        try
        {
            seq.CopyTo(tempBytes);
            return _encoding.GetChars(tempBytes.AsSpan(0, (int)byteLen), buf.AsSpan());
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(tempBytes);
        }
    }

    private T? TryTokenizeAndMap(ReadOnlySpan<char> span, long lineNumber, out FlatFlowError? error)
    {
        error = null;
        if (span.Length > 0 && span[^1] == '\r')
            span = span[..^1];
        if (span.Length == 0) return default;

        try
        {
            RawRecord record = _delimitedTokenizer is not null
                ? _delimitedTokenizer.Tokenize(span)
                : _fixedTokenizer!.Tokenize(span);
            return _mapper.Map(record);
        }
        catch (Exception ex)
        {
            error = new FlatFlowError(
                lineNumber:     lineNumber,
                category:       ErrorCategory.Conversion,
                message:        ex.Message,
                rawLine:        new string(span),
                recordType:     typeof(T).Name,
                innerException: ex);
            return default;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pipe.Complete();
    }
}
