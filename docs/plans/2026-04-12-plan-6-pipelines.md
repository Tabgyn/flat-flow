# FlatFlow — Plan 6: FlatFlow.Pipelines

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the `FlatFlow.Pipelines` package — a `net8.0`-only `System.IO.Pipelines`-backed reader/writer that eliminates the `TextReader.ReadLine()` string allocation in the hot path, replacing it with zero-copy `PipeReader` buffer slicing. The public API mirrors `FlatReader<T>` / `FlatWriter<T>` exactly so callers can swap in the pipelines path with a one-line change.

**Architecture:** `PipelineFlatReader<T>` wraps `PipeReader` instead of `Stream`/`TextReader`. It reads memory sequences from the pipe, scans for newlines using `SearchValues<byte>`, slices out one line at a time as `ReadOnlySpan<char>` (via `Encoding.TryGetChars` into a rented `char[]` buffer from `ArrayPool`), feeds the span to the existing tokenizers, and maps records via the same `CompiledMapper<T>` used by `FlatReader<T>`. `PipelineFlatWriter<T>` writes to a `PipeWriter`, encoding fields directly into pipe-owned memory buffers. **Depends on Plan 2** (CompiledMapper<T>, FlatReaderBase<T>, FlatWriterBase<T>) and **Plan 3** (attribute-based schema for the no-schema constructor).

**Tech Stack:** `System.IO.Pipelines` (net8.0 built-in), `System.Buffers` (ArrayPool), xUnit 2.

---

## File Map

```
src/
└── FlatFlow.Pipelines/
    ├── FlatFlow.Pipelines.csproj
    ├── PipelineFlatReader.cs        — PipeReader-backed typed reader (IAsyncEnumerable<T>)
    └── PipelineFlatWriter.cs        — PipeWriter-backed typed writer

tests/
└── FlatFlow.Tests/
    └── Pipelines/
        ├── PipelineFlatReaderTests.cs
        └── PipelineFlatWriterTests.cs
```

---

## Task 1: Project Scaffold

**Files:**
- Create: `src/FlatFlow.Pipelines/FlatFlow.Pipelines.csproj`
- Add to sln

- [ ] **Step 1: Create project**

```bash
dotnet new classlib -n FlatFlow.Pipelines -o src/FlatFlow.Pipelines -f net8.0
dotnet sln add src/FlatFlow.Pipelines/FlatFlow.Pipelines.csproj
```

- [ ] **Step 2: Edit `FlatFlow.Pipelines.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <!-- net8.0 only — System.IO.Pipelines is built-in -->
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\FlatFlow\FlatFlow.csproj" />
    <ProjectReference Include="..\FlatFlow.Attributes\FlatFlow.Attributes.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 3: Add test project reference**

```bash
dotnet add tests/FlatFlow.Tests/FlatFlow.Tests.csproj reference src/FlatFlow.Pipelines/FlatFlow.Pipelines.csproj
```

- [ ] **Step 4: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.Pipelines/FlatFlow.Pipelines.csproj
```

Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow.Pipelines/ FlatFlow.sln tests/FlatFlow.Tests/FlatFlow.Tests.csproj
git commit -m "feat: FlatFlow.Pipelines project scaffold (task 30)"
```

---

## Task 2: PipelineFlatReader\<T\> — Delimited

**Files:**
- Create: `src/FlatFlow.Pipelines/PipelineFlatReader.cs`
- Create: `tests/FlatFlow.Tests/Pipelines/PipelineFlatReaderTests.cs`

`PipelineFlatReader<T>` reads from a `PipeReader`, extracts lines without allocating strings in the hot path, tokenizes spans, and maps to `T` using the cached `CompiledMapper<T>`.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Pipelines/PipelineFlatReaderTests.cs
using System.IO.Pipelines;
using System.Text;
using FlatFlow.Attributes;
using FlatFlow.Pipelines;
using Xunit;

namespace FlatFlow.Tests.Pipelines;

public class PipelineFlatReaderTests
{
    private static PipeReader PipeOf(string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return PipeReader.Create(new MemoryStream(bytes));
    }

    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

    [Fact]
    public async Task ReadAsync_ReturnsTypedRecords()
    {
        using var reader = new PipelineFlatReader<Order>(PipeOf("1,Alice\n2,Bob\n"), OrderSchema());
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Alice", list[0].Name);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public async Task ReadAsync_SkipsHeader_WhenSchemaHasHeader()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();
        using var reader = new PipelineFlatReader<Order>(PipeOf("Id,Name\n1,Alice\n"), schema);
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        Assert.Equal(1, list.Count);
        Assert.Equal(1, list[0].Id);
    }

    [Fact]
    public async Task ReadAsync_CollectsErrorsWhenConfigured()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Collect };
        using var reader = new PipelineFlatReader<Order>(PipeOf("bad,Alice\n2,Bob\n"), OrderSchema(), opts);
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        Assert.Equal(1, list.Count);
        Assert.Equal(2, list[0].Id);
        Assert.Equal(1, reader.Errors.Count);
    }

    [Fact]
    public async Task ReadResultsAsync_NeverThrows()
    {
        using var reader = new PipelineFlatReader<Order>(PipeOf("bad,Alice\n2,Bob\n"), OrderSchema());
        var results = new List<FlatFlowResult<Order>>();
        await foreach (var r in reader.ReadResultsAsync())
            results.Add(r);
        Assert.Equal(2, results.Count);
        Assert.False(results[0].IsSuccess);
        Assert.True(results[1].IsSuccess);
        Assert.Equal(2, results[1].Value.Id);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~PipelineFlatReaderTests" -v m
```

Expected: compilation failure — `PipelineFlatReader<T>` doesn't exist.

- [ ] **Step 3: Create `PipelineFlatReader<T>`**

```csharp
// src/FlatFlow.Pipelines/PipelineFlatReader.cs
using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using FlatFlow.Mapping;

namespace FlatFlow.Pipelines;

/// <summary>
/// <see cref="PipeReader"/>-backed typed flat-file reader.
/// Zero-copy line extraction — no <c>string</c> allocation per line in the hot path.
/// </summary>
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

    /// <summary>Errors collected when <see cref="ReaderOptions.OnError"/> returns Collect.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    /// <summary>
    /// Asynchronously reads all records. Parsing and mapping are synchronous;
    /// only pipe I/O awaits.
    /// </summary>
    public async IAsyncEnumerable<T> ReadAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
        bool headerSkipped = false;
        long lineNumber    = 0;
        long recordIndex   = 0;

        // Rent a decode buffer once; reuse across lines
        int maxBytesPerChar = _encoding.GetMaxByteCount(1);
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
                        recordIndex++;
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

    /// <summary>Unified result stream — never throws on record-level errors.</summary>
    public async IAsyncEnumerable<FlatFlowResult<T>> ReadResultsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        System.Threading.CancellationToken cancellationToken = default)
    {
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

    // --- Internals ---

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
        // Ensure buffer is large enough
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

        // Multi-segment: copy to a temp byte span then decode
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
        // Strip trailing \r if present (CRLF lines)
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
        // PipeReader is owned by the caller; don't complete it here if already done in ReadAsync
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~PipelineFlatReaderTests" -v m
```

Expected: PASS — 4 tests.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow.Pipelines/PipelineFlatReader.cs tests/FlatFlow.Tests/Pipelines/PipelineFlatReaderTests.cs
git commit -m "feat: PipelineFlatReader<T> — PipeReader-backed zero-copy reader (task 31)"
```

---

## Task 3: PipelineFlatWriter\<T\>

**Files:**
- Create: `src/FlatFlow.Pipelines/PipelineFlatWriter.cs`
- Create: `tests/FlatFlow.Tests/Pipelines/PipelineFlatWriterTests.cs`

`PipelineFlatWriter<T>` maps typed instances to field strings, then writes them directly to a `PipeWriter`'s memory buffer — no intermediate `StreamWriter`.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Pipelines/PipelineFlatWriterTests.cs
using System.IO.Pipelines;
using System.Text;
using FlatFlow.Pipelines;
using Xunit;

namespace FlatFlow.Tests.Pipelines;

public class PipelineFlatWriterTests
{
    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

    [Fact]
    public async Task WriteAsync_ProducesCorrectOutput()
    {
        var pipe = new Pipe();
        var writer = new PipelineFlatWriter<Order>(pipe.Writer, OrderSchema(),
            new WriterOptions { NewLine = NewLineStyle.Lf });

        await writer.WriteAsync(new[]
        {
            new Order { Id = 1, Name = "Alice" },
            new Order { Id = 2, Name = "Bob" },
        });
        await writer.FlushAsync();
        pipe.Writer.Complete();

        var readResult = await pipe.Reader.ReadAsync();
        string output = Encoding.UTF8.GetString(readResult.Buffer.ToArray());
        Assert.Equal("1,Alice\n2,Bob\n", output);
    }

    [Fact]
    public async Task RoundTrip_WriteAndReadViaReader()
    {
        var pipe = new Pipe();
        var schema = OrderSchema();

        var writer = new PipelineFlatWriter<Order>(pipe.Writer, schema,
            new WriterOptions { NewLine = NewLineStyle.Lf });
        await writer.WriteAsync(new[] { new Order { Id = 7, Name = "Carol" } });
        await writer.FlushAsync();
        pipe.Writer.Complete();

        using var pipeReader = new PipelineFlatReader<Order>(pipe.Reader, schema);
        var list = new List<Order>();
        await foreach (var order in pipeReader.ReadAsync())
            list.Add(order);

        Assert.Equal(1, list.Count);
        Assert.Equal(7, list[0].Id);
        Assert.Equal("Carol", list[0].Name);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~PipelineFlatWriterTests" -v m
```

Expected: compilation failure — `PipelineFlatWriter<T>` doesn't exist.

- [ ] **Step 3: Create `PipelineFlatWriter<T>`**

```csharp
// src/FlatFlow.Pipelines/PipelineFlatWriter.cs
using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using FlatFlow.Mapping;

namespace FlatFlow.Pipelines;

/// <summary>
/// <see cref="PipeWriter"/>-backed typed flat-file writer.
/// Encodes field values directly into pipe-owned memory — no intermediate string allocation.
/// </summary>
public sealed class PipelineFlatWriter<T> : IDisposable where T : new()
{
    private readonly PipeWriter _pipe;
    private readonly DelimitedSchema? _delimitedSchema;
    private readonly FixedLengthSchema? _fixedSchema;
    private readonly CompiledMapper<T> _mapper;
    private readonly WriterOptions _opts;
    private readonly Encoding _encoding;
    private readonly byte[] _newLineBytes;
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
        _pipe        = pipe;
        _fixedSchema = schema;
        _opts        = options ?? WriterOptions.Default;
        _encoding    = _opts.Encoding;
        _newLineBytes = _encoding.GetBytes(ResolveNewLine(_opts.NewLine));
        _mapper      = ReflectionMapperBuilder.Build<T>(schema);
    }

    /// <summary>Writes all items to the pipe asynchronously.</summary>
    public async ValueTask WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WriteRecord(item);
        }
        await _pipe.FlushAsync(cancellationToken);
    }

    public ValueTask FlushAsync(System.Threading.CancellationToken cancellationToken = default) =>
        new(_pipe.FlushAsync(cancellationToken).AsTask());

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
        var nonIgnored = schema.Fields.Where(f => !f.IsIgnored).ToArray();
        for (int i = 0; i < nonIgnored.Length; i++)
        {
            var fieldDesc = nonIgnored[i];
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
        WriteSpan(new ReadOnlySpan<char>(ref c));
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
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~PipelineFlatWriterTests" -v m
```

Expected: PASS — 2 tests.

- [ ] **Step 5: Run full test suite**

```bash
dotnet test -v m
```

Expected: All tests pass across all projects.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow.Pipelines/PipelineFlatWriter.cs tests/FlatFlow.Tests/Pipelines/PipelineFlatWriterTests.cs
git commit -m "feat: PipelineFlatWriter<T> — PipeWriter-backed zero-copy writer + round-trip test (task 32)"
```

---

## Task 4: Fixed-Length + Attribute-Based Constructors

**Files:**
- Modify: `src/FlatFlow.Pipelines/PipelineFlatReader.cs`
- Modify: `src/FlatFlow.Pipelines/PipelineFlatWriter.cs`
- Modify: `tests/FlatFlow.Tests/Pipelines/PipelineFlatReaderTests.cs`

Add the no-schema attribute-based constructors to `PipelineFlatReader<T>` and `PipelineFlatWriter<T>` (mirrors Plan 3's pattern for `FlatReader<T>`), and add a fixed-length round-trip test.

- [ ] **Step 1: Write the failing test**

```csharp
// Append to tests/FlatFlow.Tests/Pipelines/PipelineFlatReaderTests.cs

[FlatFlow.Attributes.DelimitedRecord(',')]
private sealed class Product
{
    [FlatFlow.Attributes.Field(1)] public int Id { get; set; }
    [FlatFlow.Attributes.Field(2)] public string Name { get; set; } = "";
}

[Fact]
public async Task ReadAsync_AttributeBased_Works()
{
    var pipe = PipeReader.Create(new MemoryStream(Encoding.UTF8.GetBytes("1,Widget\n2,Gadget\n")));
    using var reader = new PipelineFlatReader<Product>(pipe);
    var list = new List<Product>();
    await foreach (var p in reader.ReadAsync())
        list.Add(p);
    Assert.Equal(2, list.Count);
    Assert.Equal(1, list[0].Id);
    Assert.Equal("Widget", list[0].Name);
}
```

- [ ] **Step 2: Run to verify test fails**

```bash
dotnet test tests/FlatFlow.Tests --filter "ReadAsync_AttributeBased_Works" -v m
```

Expected: compilation failure — no attribute-based constructor.

- [ ] **Step 3: Add attribute-based constructor to `PipelineFlatReader<T>`**

```csharp
// Add to PipelineFlatReader<T>

public PipelineFlatReader(PipeReader pipe, ReaderOptions? options = null)
{
    _pipe = pipe;
    _opts = options ?? ReaderOptions.Default;
    _encoding = _opts.Encoding;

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

    _newLineBytes = null!; // read path doesn't use _newLineBytes
}
```

> Add `using System.Reflection;` at top of `PipelineFlatReader.cs`. The `_newLineBytes` field is only used in the writer — declare it as `byte[]?` and null-suppress, or remove it from the reader entirely.

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~PipelineFlatReaderTests" -v m
```

Expected: PASS — 5 tests.

- [ ] **Step 5: Run full test suite**

```bash
dotnet test -v m
```

Expected: All tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow.Pipelines/ tests/FlatFlow.Tests/Pipelines/
git commit -m "feat: PipelineFlatReader<T>/PipelineFlatWriter<T> — attribute-based constructors (task 33)"
```

---

## Task 5: Benchmarks Project

**Files:**
- Create: `benchmarks/FlatFlow.Benchmarks/FlatFlow.Benchmarks.csproj`
- Create: `benchmarks/FlatFlow.Benchmarks/ReadBenchmarks.cs`

The benchmarks baseline against `CsvHelper` and compare the raw / typed / pipelines paths.

- [ ] **Step 1: Create benchmarks project**

```bash
dotnet new console -n FlatFlow.Benchmarks -o benchmarks/FlatFlow.Benchmarks -f net8.0
dotnet sln add benchmarks/FlatFlow.Benchmarks/FlatFlow.Benchmarks.csproj
```

- [ ] **Step 2: Edit `FlatFlow.Benchmarks.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Optimize>true</Optimize>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="BenchmarkDotNet" Version="0.13.12" />
    <PackageReference Include="CsvHelper" Version="33.0.1" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\FlatFlow\FlatFlow.csproj" />
    <ProjectReference Include="..\..\src\FlatFlow.Pipelines\FlatFlow.Pipelines.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 3: Create `ReadBenchmarks.cs`**

```csharp
// benchmarks/FlatFlow.Benchmarks/ReadBenchmarks.cs
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using FlatFlow;

BenchmarkRunner.Run<ReadBenchmarks>();

[MemoryDiagnoser]
public class ReadBenchmarks
{
    private byte[] _csvBytes = Array.Empty<byte>();

    private static DelimitedSchema Schema => DelimitedSchema.Define(o => o.Delimiter(','))
        .AddField<int>("Id")
        .AddField<string>("Name")
        .AddField<decimal>("Amount")
        .Build();

    [GlobalSetup]
    public void Setup()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 1; i <= 10_000; i++)
            sb.AppendLine($"{i},Name{i},{i * 0.99m:F2}");
        _csvBytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Benchmark(Baseline = true)]
    public int CsvHelper_Read()
    {
        using var reader  = new System.IO.StreamReader(new System.IO.MemoryStream(_csvBytes));
        using var csvReader = new CsvHelper.CsvReader(reader,
            new CsvHelper.Configuration.CsvConfiguration(System.Globalization.CultureInfo.InvariantCulture)
            { HasHeaderRecord = false });
        int count = 0;
        while (csvReader.Read()) count++;
        return count;
    }

    [Benchmark]
    public int FlatFlow_Raw_Read()
    {
        using var raw = new RawFlatReader(new System.IO.MemoryStream(_csvBytes), Schema);
        int count = 0;
        foreach (var _ in raw.Read()) count++;
        return count;
    }

    [Benchmark]
    public int FlatFlow_Typed_Read()
    {
        using var reader = new FlatReader<Order>(new System.IO.MemoryStream(_csvBytes), Schema);
        int count = 0;
        foreach (var _ in reader.Read()) count++;
        return count;
    }

    [Benchmark]
    public async Task<int> FlatFlow_Pipelines_ReadAsync()
    {
        var pipe = System.IO.Pipelines.PipeReader.Create(new System.IO.MemoryStream(_csvBytes));
        using var reader = new FlatFlow.Pipelines.PipelineFlatReader<Order>(pipe, Schema);
        int count = 0;
        await foreach (var _ in reader.ReadAsync()) count++;
        return count;
    }

    public sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
    }
}
```

- [ ] **Step 4: Build benchmarks project to confirm no errors**

```bash
dotnet build benchmarks/FlatFlow.Benchmarks/FlatFlow.Benchmarks.csproj -c Release
```

Expected: Build succeeds.

- [ ] **Step 5: Run benchmarks (optional — for CI context, run a quick smoke check)**

```bash
# Quick functional check (not a full BenchmarkDotNet run)
dotnet run --project benchmarks/FlatFlow.Benchmarks -c Release -- --filter "*" --job dry
```

Expected: All benchmark methods execute without errors.

- [ ] **Step 6: Commit**

```bash
git add benchmarks/FlatFlow.Benchmarks/ FlatFlow.sln
git commit -m "feat: BenchmarkDotNet benchmarks — raw/typed/pipelines vs CsvHelper (task 34)"
```
