using System.Text;

namespace FlatFlow;

/// <summary>
/// Writes raw field values to a flat file, applying delimiter insertion (delimited)
/// or padding/alignment (fixed-length).
/// </summary>
public sealed class RawFlatWriter : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly DelimitedSchema? _delimitedSchema;
    private readonly FixedLengthSchema? _fixedSchema;
    private readonly WriterOptions _opts;
    private readonly IReadOnlyList<FieldDescriptor>? _nonIgnoredFields;
    private bool _disposed;

    public RawFlatWriter(Stream stream, DelimitedSchema schema, WriterOptions? options = null, bool leaveOpen = false)
    {
        _opts = options ?? WriterOptions.Default;
        _delimitedSchema = schema;
        _writer = new StreamWriter(stream, _opts.Encoding, bufferSize: 4096, leaveOpen: leaveOpen);
        _writer.NewLine = ResolveNewLine(_opts.NewLine);
    }

    public RawFlatWriter(Stream stream, FixedLengthSchema schema, WriterOptions? options = null, bool leaveOpen = false)
    {
        _opts = options ?? WriterOptions.Default;
        _fixedSchema = schema;
        _writer = new StreamWriter(stream, _opts.Encoding, bufferSize: 4096, leaveOpen: leaveOpen);
        _writer.NewLine = ResolveNewLine(_opts.NewLine);

        var nonIgnored = new List<FieldDescriptor>();
        foreach (var f in schema.Fields)
            if (!f.IsIgnored) nonIgnored.Add(f);
        _nonIgnoredFields = nonIgnored;
    }

    /// <summary>
    /// Writes one record. <paramref name="fields"/> must contain one value per non-ignored field,
    /// in schema order.
    /// </summary>
    /// <exception cref="FlatFlowException">
    /// Thrown if the field count doesn't match, or if a value exceeds the field width
    /// and <see cref="WriterOptions.FieldTruncation"/> is <see cref="TruncationPolicy.Throw"/>.
    /// </exception>
    public void WriteRecord(params string[] fields)
    {
        if (_delimitedSchema is not null)
            WriteDelimited(fields, _delimitedSchema);
        else
            WriteFixed(fields, _fixedSchema!);

        _writer.WriteLine();
    }

    private void WriteDelimited(string[] fields, DelimitedSchema schema)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) _writer.Write(schema.Delimiter);
            var field = fields[i].AsSpan();
            bool needsQuoting = field.IndexOf(schema.Delimiter) >= 0 ||
                                field.IndexOf(schema.QuoteChar) >= 0 ||
                                field.IndexOf('\n') >= 0 ||
                                field.IndexOf('\r') >= 0;

            if (needsQuoting)
            {
                _writer.Write(schema.QuoteChar);
                foreach (char c in field)
                {
                    if (c == schema.QuoteChar) _writer.Write(schema.QuoteChar);
                    _writer.Write(c);
                }
                _writer.Write(schema.QuoteChar);
            }
            else
            {
                _writer.Write(field);
            }
        }
    }

    private void WriteFixed(string[] fields, FixedLengthSchema schema)
    {
        if (fields.Length != _nonIgnoredFields!.Count)
            throw new FlatFlowException(
                $"Expected {_nonIgnoredFields.Count} field(s) but received {fields.Length}. " +
                $"Pass one value per non-ignored field in schema order.");

        for (int i = 0; i < _nonIgnoredFields.Count; i++)
        {
            var fieldDesc = _nonIgnoredFields[i];
            var value = fields[i].AsSpan();

            if (value.Length > fieldDesc.Width)
            {
                if (_opts.FieldTruncation == TruncationPolicy.Throw)
                    throw new FlatFlowException(
                        $"Field '{fieldDesc.Name}' value is {value.Length} chars but width is {fieldDesc.Width}. " +
                        $"Set WriterOptions.FieldTruncation = Silent to truncate silently.");
                value = value[..fieldDesc.Width];
            }

            int padding = fieldDesc.Width - value.Length;
            if (fieldDesc.Alignment == Alignment.Right)
            {
                for (int p = 0; p < padding; p++) _writer.Write(fieldDesc.PaddingChar);
                _writer.Write(value);
            }
            else
            {
                _writer.Write(value);
                for (int p = 0; p < padding; p++) _writer.Write(fieldDesc.PaddingChar);
            }
        }
    }

    public void Flush() => _writer.Flush();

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
        _writer.Dispose();
    }
}
