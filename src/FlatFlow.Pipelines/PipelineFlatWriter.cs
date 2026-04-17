using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using FlatFlow.Mapping;

namespace FlatFlow.Pipelines;

public sealed class PipelineFlatWriter<T> : IDisposable where T : new()
{
    private readonly PipeWriter _pipe;
    private readonly DelimitedSchema? _delimitedSchema;
    private readonly FixedLengthSchema? _fixedSchema;
    private readonly CompiledMapper<T> _mapper;
    private readonly WriterOptions _opts;
    private readonly Encoding _encoding;
    private readonly byte[] _newLineBytes;
    private readonly FieldDescriptor[]? _fixedFields;
    private bool _disposed;

    public PipelineFlatWriter(PipeWriter pipe, DelimitedSchema schema,
        WriterOptions? options = null)
    {
        _pipe            = pipe;
        _delimitedSchema = schema;
        _opts            = options ?? WriterOptions.Default;
        _encoding        = _opts.Encoding;
        _newLineBytes    = _encoding.GetBytes(ResolveNewLine(_opts.NewLine));
        _mapper          = ReflectionMapperBuilder.Build<T>(schema);
    }

    public PipelineFlatWriter(PipeWriter pipe, FixedLengthSchema schema,
        WriterOptions? options = null)
    {
        _pipe         = pipe;
        _fixedSchema  = schema;
        _opts         = options ?? WriterOptions.Default;
        _encoding     = _opts.Encoding;
        _newLineBytes = _encoding.GetBytes(ResolveNewLine(_opts.NewLine));
        _mapper       = ReflectionMapperBuilder.Build<T>(schema);
        _fixedFields  = schema.Fields.Where(f => !f.IsIgnored).ToArray();
    }

    public async ValueTask WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PipelineFlatWriter<T>));
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WriteRecord(item);
        }
        await _pipe.FlushAsync(cancellationToken);
    }

    public ValueTask<System.IO.Pipelines.FlushResult> FlushAsync(
        System.Threading.CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PipelineFlatWriter<T>));
        return _pipe.FlushAsync(cancellationToken);
    }

    private void WriteRecord(T item)
    {
        string[] fields = _mapper.Unmap(item);

        if (_delimitedSchema is not null)
            WriteDelimited(fields, _delimitedSchema);
        else
            WriteFixed(fields, _fixedSchema!);

        WriteBytes(_newLineBytes);
    }

    private void WriteDelimited(string[] fields, DelimitedSchema schema)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) WriteByte((byte)schema.Delimiter);

            var field = fields[i].AsSpan();
            bool needsQuoting = field.IndexOf(schema.Delimiter) >= 0 ||
                                field.IndexOf(schema.QuoteChar) >= 0 ||
                                field.IndexOf('\n') >= 0 ||
                                field.IndexOf('\r') >= 0;

            if (needsQuoting)
            {
                WriteByte((byte)schema.QuoteChar);
                foreach (char c in field)
                {
                    if (c == schema.QuoteChar) WriteByte((byte)schema.QuoteChar);
                    WriteChar(c);
                }
                WriteByte((byte)schema.QuoteChar);
            }
            else
            {
                WriteSpan(field);
            }
        }
    }

    private void WriteFixed(string[] fields, FixedLengthSchema schema)
    {
        for (int i = 0; i < _fixedFields!.Length; i++)
        {
            var fieldDesc = _fixedFields[i];
            var value = fields[i].AsSpan();

            if (value.Length > fieldDesc.Width)
            {
                if (_opts.FieldTruncation == TruncationPolicy.Throw)
                    throw new FlatFlowException(
                        $"Field '{fieldDesc.Name}' value is {value.Length} chars but width is {fieldDesc.Width}.");
                value = value[..fieldDesc.Width];
            }

            int padding = fieldDesc.Width - value.Length;
            if (fieldDesc.Alignment == Alignment.Right)
            {
                for (int p = 0; p < padding; p++) WriteChar(fieldDesc.PaddingChar);
                WriteSpan(value);
            }
            else
            {
                WriteSpan(value);
                for (int p = 0; p < padding; p++) WriteChar(fieldDesc.PaddingChar);
            }
        }
    }

    private void WriteSpan(ReadOnlySpan<char> chars)
    {
        int maxBytes = _encoding.GetMaxByteCount(chars.Length);
        var mem      = _pipe.GetMemory(maxBytes);
        int written  = _encoding.GetBytes(chars, mem.Span);
        _pipe.Advance(written);
    }

    private void WriteChar(char c)
    {
        ReadOnlySpan<char> s = stackalloc char[] { c };
        WriteSpan(s);
    }

    private void WriteByte(byte b)
    {
        var mem = _pipe.GetMemory(1);
        mem.Span[0] = b;
        _pipe.Advance(1);
    }

    private void WriteBytes(byte[] bytes)
    {
        var mem = _pipe.GetMemory(bytes.Length);
        bytes.AsSpan().CopyTo(mem.Span);
        _pipe.Advance(bytes.Length);
    }

    private static string ResolveNewLine(NewLineStyle style) => style switch
    {
        NewLineStyle.CrLf        => "\r\n",
        NewLineStyle.Lf          => "\n",
        NewLineStyle.Cr          => "\r",
        NewLineStyle.Environment => Environment.NewLine,
        _                        => Environment.NewLine,
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pipe.Complete();
    }
}
