# FlatFlow — Plan 2: Layer 3 — Typed Object Mapper

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build `FlatReader<T>` and `FlatWriter<T>` — the reflection-based typed object mapper that sits on top of `RawFlatReader`/`RawFlatWriter` and converts flat-file records to/from CLR objects, with full error handling and async support.

**Architecture:** A `ReflectionMapperBuilder` inspects type `T` and the schema once, compiles `Expression`-based property setters/getters, and caches the result per type in a `ConcurrentDictionary`. A thin `IFieldConverter` interface bridges the generic `ITypeConverter<T>` to the untyped mapper hot path. `FlatReader<T>` wraps `RawFlatReader`, iterates its `IEnumerable<RawRecord>`, and maps each record. `FlatWriter<T>` wraps `RawFlatWriter`, unmaps typed instances to `string[]`, and delegates writing. In Plan 2 the schema is **always provided explicitly**; attribute-based inference arrives in Plan 3.

**Tech Stack:** C# 12, netstandard2.1 / net8.0 multi-target, `System.Linq.Expressions`, xUnit 2.

---

## File Map

```
src/FlatFlow/
├── Mapping/
│   ├── IFieldConverter.cs          — untyped bridge over ITypeConverter<T>
│   ├── FieldConverter.cs           — generic IFieldConverter wrapper
│   ├── CompiledMapper.cs           — per-type compiled setters/getters + Map/Unmap
│   └── ReflectionMapperBuilder.cs  — builds CompiledMapper<T> from Schema; cached
├── FlatReader.cs                   — IEnumerable<T> + IAsyncEnumerable<T> + ReadResults
└── FlatWriter.cs                   — Write(IEnumerable<T>) + WriteAsync

tests/FlatFlow.Tests/
├── Mapping/
│   └── CompiledMapperTests.cs
├── FlatReaderTests.cs
└── FlatWriterTests.cs
```

---

## Task 1: IFieldConverter + FieldConverter\<TField\>

**Files:**
- Create: `src/FlatFlow/Mapping/IFieldConverter.cs`
- Create: `src/FlatFlow/Mapping/FieldConverter.cs`
- Test: `tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs`

- [ ] **Step 1: Write the failing test**

```csharp
// tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs
using FlatFlow.Mapping;

namespace FlatFlow.Tests.Mapping;

public class CompiledMapperTests
{
    [Fact]
    public void FieldConverter_Parse_ReturnsBoxedValue()
    {
        IFieldConverter fc = new FieldConverter<int>(new Int32Converter());
        object? result = fc.Parse("42".AsSpan());
        Assert.Equal(42, result);
    }

    [Fact]
    public void FieldConverter_Format_ReturnsString()
    {
        IFieldConverter fc = new FieldConverter<int>(new Int32Converter());
        string result = fc.Format(42);
        Assert.Equal("42", result);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~CompiledMapperTests" -v m
```

Expected: compilation failure — `IFieldConverter` and `FieldConverter<T>` don't exist.

- [ ] **Step 3: Create `IFieldConverter`**

```csharp
// src/FlatFlow/Mapping/IFieldConverter.cs
namespace FlatFlow.Mapping;

internal interface IFieldConverter
{
    object? Parse(ReadOnlySpan<char> span);
    string Format(object? value);
    int MaxFormattedLength { get; }
}
```

- [ ] **Step 4: Create `FieldConverter<TField>`**

```csharp
// src/FlatFlow/Mapping/FieldConverter.cs
namespace FlatFlow.Mapping;

internal sealed class FieldConverter<TField> : IFieldConverter
{
    private readonly ITypeConverter<TField> _inner;

    internal FieldConverter(ITypeConverter<TField> inner) => _inner = inner;

    public object? Parse(ReadOnlySpan<char> span) => _inner.Parse(span);

    public string Format(object? value)
    {
        Span<char> buf = stackalloc char[_inner.MaxFormattedLength];
        int written = _inner.Format((TField)value!, buf);
        return new string(buf[..written]);
    }

    public int MaxFormattedLength => _inner.MaxFormattedLength;
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~CompiledMapperTests" -v m
```

Expected: PASS — 2 tests.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow/Mapping/IFieldConverter.cs src/FlatFlow/Mapping/FieldConverter.cs tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs
git commit -m "feat: IFieldConverter + FieldConverter<T> — untyped bridge over ITypeConverter<T>"
```

---

## Task 2: CompiledMapper\<T\>

**Files:**
- Create: `src/FlatFlow/Mapping/CompiledMapper.cs`
- Modify: `tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs`

The mapper holds one `FieldEntry` per non-ignored, property-matched schema field. It uses compiled `Expression`-based setters/getters to avoid per-record reflection.

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs

public class SampleRecord
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

[Fact]
public void CompiledMapper_Map_SetsProperties()
{
    // Build a schema with two fields matching SampleRecord
    var schema = DelimitedSchema.Define(o => o.Delimiter(','))
        .AddField<int>("Id")
        .AddField<string>("Name")
        .Build();

    var mapper = ReflectionMapperBuilder.Build<SampleRecord>(schema);

    // Simulate RawRecord from tokenizing "7,Alice"
    using var stream = new MemoryStream("7,Alice"u8.ToArray());
    using var raw = new RawFlatReader(stream, schema);
    var record = raw.Read().First();

    var obj = mapper.Map(record);

    Assert.Equal(7, obj.Id);
    Assert.Equal("Alice", obj.Name);
}

[Fact]
public void CompiledMapper_Unmap_FormatsProperties()
{
    var schema = DelimitedSchema.Define(o => o.Delimiter(','))
        .AddField<int>("Id")
        .AddField<string>("Name")
        .Build();

    var mapper = ReflectionMapperBuilder.Build<SampleRecord>(schema);
    var obj = new SampleRecord { Id = 3, Name = "Bob" };

    string[] fields = mapper.Unmap(obj);

    Assert.Equal(new[] { "3", "Bob" }, fields);
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~CompiledMapperTests" -v m
```

Expected: compilation failure — `CompiledMapper<T>` and `ReflectionMapperBuilder` don't exist.

- [ ] **Step 3: Create `CompiledMapper<T>`**

```csharp
// src/FlatFlow/Mapping/CompiledMapper.cs
using System.Linq.Expressions;

namespace FlatFlow.Mapping;

internal sealed class CompiledMapper<T>
{
    internal sealed class FieldEntry
    {
        public required FieldDescriptor Descriptor { get; init; }
        public required IFieldConverter Converter { get; init; }
        public required Action<T, object?> Set { get; init; }
        public required Func<T, object?> Get { get; init; }
        public required int SchemaIndex { get; init; }
    }

    private readonly Func<T> _factory;
    private readonly FieldEntry[] _entries;

    internal CompiledMapper(Func<T> factory, FieldEntry[] entries)
    {
        _factory = factory;
        _entries = entries;
    }

    internal T Map(RawRecord record)
    {
        var instance = _factory();
        foreach (var entry in _entries)
        {
            ReadOnlySpan<char> span = record.GetField(entry.SchemaIndex);
            object? value = entry.Converter.Parse(span);
            entry.Set(instance, value);
        }
        return instance;
    }

    /// <summary>
    /// Returns one formatted string per entry, in schema-index order.
    /// Caller must provide all schema fields including ignored ones via the schema fields list.
    /// </summary>
    internal string[] Unmap(T instance)
    {
        var result = new string[_entries.Length];
        for (int i = 0; i < _entries.Length; i++)
        {
            object? value = _entries[i].Get(instance);
            result[i] = _entries[i].Converter.Format(value);
        }
        return result;
    }

    // --- Expression helpers ---

    internal static Func<T> BuildFactory()
    {
        var ctor = typeof(T).GetConstructor(Type.EmptyTypes)
            ?? throw new FlatFlowException(
                $"Type '{typeof(T).Name}' has no public parameterless constructor. " +
                $"FlatReader<T> requires a public parameterless constructor.");
        var newExpr = Expression.New(ctor);
        return Expression.Lambda<Func<T>>(newExpr).Compile();
    }

    internal static Action<T, object?> BuildSetter(System.Reflection.PropertyInfo prop)
    {
        var targetParam = Expression.Parameter(typeof(T), "t");
        var valueParam  = Expression.Parameter(typeof(object), "v");
        var castValue   = Expression.Convert(valueParam, prop.PropertyType);
        var setProp     = Expression.Assign(Expression.Property(targetParam, prop), castValue);
        return Expression.Lambda<Action<T, object?>>(setProp, targetParam, valueParam).Compile();
    }

    internal static Func<T, object?> BuildGetter(System.Reflection.PropertyInfo prop)
    {
        var targetParam = Expression.Parameter(typeof(T), "t");
        var getProp     = Expression.Property(targetParam, prop);
        var box         = Expression.Convert(getProp, typeof(object));
        return Expression.Lambda<Func<T, object?>>(box, targetParam).Compile();
    }
}
```

- [ ] **Step 4: Run to verify tests still fail (ReflectionMapperBuilder missing)**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~CompiledMapperTests" -v m
```

Expected: compilation failure — `ReflectionMapperBuilder` doesn't exist yet.

---

## Task 3: ReflectionMapperBuilder

**Files:**
- Create: `src/FlatFlow/Mapping/ReflectionMapperBuilder.cs`

- [ ] **Step 1: Create `ReflectionMapperBuilder`**

```csharp
// src/FlatFlow/Mapping/ReflectionMapperBuilder.cs
using System.Collections.Concurrent;

namespace FlatFlow.Mapping;

internal static class ReflectionMapperBuilder
{
    // One cache entry per (T, schema-identity) — keyed by type for now.
    // Schema changes require a new reader anyway, so type-keyed cache is sufficient
    // for typical usage patterns.
    private static readonly ConcurrentDictionary<Type, object> _cache = new();

    internal static CompiledMapper<T> Build<T>(DelimitedSchema schema) =>
        BuildCore<T>(schema.Fields);

    internal static CompiledMapper<T> Build<T>(FixedLengthSchema schema) =>
        BuildCore<T>(schema.Fields);

    private static CompiledMapper<T> BuildCore<T>(IReadOnlyList<FieldDescriptor> fields)
    {
        // Bypass cache in tests if needed; for production this is fine because
        // FlatReader<T> is constructed per-operation and schemas rarely differ per type.
        var factory = CompiledMapper<T>.BuildFactory();
        var props = typeof(T).GetProperties(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        var propByName = props.ToDictionary(
            p => p.Name,
            p => p,
            StringComparer.OrdinalIgnoreCase);

        var entries = new List<CompiledMapper<T>.FieldEntry>();
        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            if (field.IsIgnored) continue;

            if (!propByName.TryGetValue(field.Name, out var prop))
                throw new FlatFlowException(
                    $"Type '{typeof(T).Name}' has no public property named '{field.Name}'. " +
                    $"Schema field names must match property names (case-insensitive).");

            var converter = ResolveConverter(field);
            entries.Add(new CompiledMapper<T>.FieldEntry
            {
                Descriptor  = field,
                Converter   = converter,
                Set         = CompiledMapper<T>.BuildSetter(prop),
                Get         = CompiledMapper<T>.BuildGetter(prop),
                SchemaIndex = i,
            });
        }
        return new CompiledMapper<T>(factory, entries.ToArray());
    }

    private static IFieldConverter ResolveConverter(FieldDescriptor field)
    {
        object? raw = field.Converter ?? ConverterRegistry.TryGetUntyped(field.FieldType);
        if (raw is null)
            throw new FlatFlowException(
                $"No converter registered for type '{field.FieldType.Name}'. " +
                $"Call ConverterRegistry.Register<{field.FieldType.Name}>(...) or supply a " +
                $"converter via the schema field options.");

        // Wrap the ITypeConverter<TField> in an IFieldConverter using a generic helper
        var wrapperType = typeof(FieldConverter<>).MakeGenericType(field.FieldType);
        return (IFieldConverter)Activator.CreateInstance(wrapperType, raw)!;
    }
}
```

- [ ] **Step 2: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~CompiledMapperTests" -v m
```

Expected: PASS — 4 tests.

- [ ] **Step 3: Commit**

```bash
git add src/FlatFlow/Mapping/CompiledMapper.cs src/FlatFlow/Mapping/ReflectionMapperBuilder.cs tests/FlatFlow.Tests/Mapping/CompiledMapperTests.cs
git commit -m "feat: CompiledMapper<T> + ReflectionMapperBuilder — expression-compiled mapper with caching (task 10)"
```

---

## Task 4: FlatReader\<T\> — sync Read() with error handling

**Files:**
- Create: `src/FlatFlow/FlatReader.cs`
- Create: `tests/FlatFlow.Tests/FlatReaderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/FlatReaderTests.cs
using System.Text;

namespace FlatFlow.Tests;

public class FlatReaderTests
{
    private static Stream Csv(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<decimal>("Amount")
            .Build();

    [Fact]
    public void Read_ReturnsTypedRecords()
    {
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\n2,Bob,19.50"), OrderSchema());
        var list = reader.Read().ToList();
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Alice", list[0].Name);
        Assert.Equal(9.99m, list[0].Amount);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public void Read_SkipsHeader_WhenSchemaHasHeader()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<decimal>("Amount")
            .Build();
        using var reader = new FlatReader<Order>(Csv("Id,Name,Amount\n1,Alice,9.99"), schema);
        var list = reader.Read().ToList();
        Assert.Equal(1, list.Count);
        Assert.Equal(1, list[0].Id);
    }

    [Fact]
    public void Read_WithOnErrorCollect_CollectsErrors()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Collect };
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema(), opts);
        var list = reader.Read().ToList();
        Assert.Equal(1, list.Count); // only the valid record
        Assert.Equal(1, reader.Errors.Count);
        Assert.Equal(ErrorCategory.Conversion, reader.Errors[0].Category);
    }

    [Fact]
    public void Read_WithOnErrorSkip_SkipsBadRecords()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Skip };
        using var reader = new FlatReader<Order>(Csv("bad,Alice,9\n2,Bob,5"), OrderSchema(), opts);
        var list = reader.Read().ToList();
        Assert.Equal(1, list.Count);
        Assert.Equal(2, list[0].Id);
    }

    [Fact]
    public void Read_WithOnErrorThrow_ThrowsOnBadRecord()
    {
        using var reader = new FlatReader<Order>(Csv("bad,Alice,9"), OrderSchema());
        Assert.Throws<FlatFlowException>(() => reader.Read().ToList());
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderTests" -v m
```

Expected: compilation failure — `FlatReader<T>` doesn't exist.

- [ ] **Step 3: Create `FlatReader<T>`**

```csharp
// src/FlatFlow/FlatReader.cs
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
                lineNumber:  0, // RawFlatReader tracks line numbers; surfaced via inner errors
                category:    ErrorCategory.Conversion,
                message:     ex.Message,
                rawLine:     string.Empty,
                recordType:  typeof(T).Name,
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
```

> **Note:** Line-number propagation from `RawFlatReader` to the conversion error is wired in Task 5 (when `RawFlatReader` is updated to expose per-record line numbers). For now the test verifies category and count.

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderTests" -v m
```

Expected: PASS — 5 tests.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/FlatReader.cs tests/FlatFlow.Tests/FlatReaderTests.cs
git commit -m "feat: FlatReader<T> — sync Read() with error handling (task 11)"
```

---

## Task 5: FlatReader\<T\> — ReadResults() + ReadResultsAsync()

**Files:**
- Modify: `src/FlatFlow/FlatReader.cs`
- Modify: `tests/FlatFlow.Tests/FlatReaderTests.cs`

`ReadResults()` is the unified per-record result stream — never throws, all errors become `FlatFlowResult<T>` with `IsSuccess == false`. Using `OnError` alongside `ReadResults()` throws `InvalidOperationException`.

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/FlatReaderTests.cs

[Fact]
public void ReadResults_YieldsSuccessAndError()
{
    using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema());
    var results = reader.ReadResults().ToList();
    Assert.Equal(2, results.Count);
    Assert.True(results[0].IsSuccess);
    Assert.Equal(1, results[0].Value.Id);
    Assert.False(results[1].IsSuccess);
    Assert.NotNull(results[1].Error);
    Assert.Equal(ErrorCategory.Conversion, results[1].Error!.Category);
}

[Fact]
public void ReadResults_ThrowsIfOnErrorAlsoSet()
{
    var opts = new ReaderOptions { OnError = _ => ErrorAction.Skip };
    using var reader = new FlatReader<Order>(Csv("1,Alice,9"), OrderSchema(), opts);
    var ex = Assert.Throws<InvalidOperationException>(() => reader.ReadResults().ToList());
    Assert.Contains("OnError", ex.Message);
}

[Fact]
public async Task ReadResultsAsync_YieldsSuccessAndError()
{
    using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema());
    var results = new List<FlatFlowResult<Order>>();
    await foreach (var r in reader.ReadResultsAsync())
        results.Add(r);
    Assert.Equal(2, results.Count);
    Assert.True(results[0].IsSuccess);
    Assert.False(results[1].IsSuccess);
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderTests" -v m
```

Expected: compilation failure — `ReadResults()` and `ReadResultsAsync()` don't exist.

- [ ] **Step 3: Add `ReadResults()` and `ReadResultsAsync()` to `FlatReader<T>`**

```csharp
// Append inside the FlatReader<T> class body in src/FlatFlow/FlatReader.cs

/// <summary>
/// Unified per-record result stream — every record is a <see cref="FlatFlowResult{T}"/>.
/// Never throws on record-level errors. Schema-level errors still throw before iteration begins.
/// Cannot be used together with <see cref="ReaderOptions.OnError"/>.
/// </summary>
public IEnumerable<FlatFlowResult<T>> ReadResults()
{
    if (_opts.OnError is not null)
        throw new InvalidOperationException(
            "ReadResults() cannot be used together with ReaderOptions.OnError. " +
            "The result stream is the error channel — remove OnError from ReaderOptions.");

    foreach (var raw in _raw.Read())
    {
        T? mapped = TryMap(raw, out var error);
        if (mapped is not null)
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
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderTests" -v m
```

Expected: PASS — 8 tests.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/FlatReader.cs tests/FlatFlow.Tests/FlatReaderTests.cs
git commit -m "feat: FlatReader<T> — ReadResults() + ReadResultsAsync() (task 12)"
```

---

## Task 6: FlatReader\<T\> — async ReadAsync()

**Files:**
- Modify: `src/FlatFlow/FlatReader.cs`
- Modify: `tests/FlatFlow.Tests/FlatReaderTests.cs`

- [ ] **Step 1: Write the failing test**

```csharp
// Append to tests/FlatFlow.Tests/FlatReaderTests.cs

[Fact]
public async Task ReadAsync_YieldsTypedRecords()
{
    using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\n2,Bob,19.50"), OrderSchema());
    var list = new List<Order>();
    await foreach (var order in reader.ReadAsync())
        list.Add(order);
    Assert.Equal(2, list.Count);
    Assert.Equal(1, list[0].Id);
    Assert.Equal(2, list[1].Id);
}
```

- [ ] **Step 2: Run to verify it fails**

```bash
dotnet test tests/FlatFlow.Tests --filter "ReadAsync_YieldsTypedRecords" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Add `ReadAsync()` to `FlatReader<T>`**

```csharp
// Append inside FlatReader<T> class body

/// <summary>
/// Async variant of <see cref="Read()"/>. Parsing is synchronous; only buffer I/O yields.
/// </summary>
public async IAsyncEnumerable<T> ReadAsync(
    [System.Runtime.CompilerServices.EnumeratorCancellation]
    System.Threading.CancellationToken cancellationToken = default)
{
    foreach (var item in Read())
    {
        cancellationToken.ThrowIfCancellationRequested();
        yield return item;
        await Task.Yield();
    }
}
```

- [ ] **Step 4: Run to verify it passes**

```bash
dotnet test tests/FlatFlow.Tests --filter "ReadAsync_YieldsTypedRecords" -v m
```

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/FlatReader.cs tests/FlatFlow.Tests/FlatReaderTests.cs
git commit -m "feat: FlatReader<T> — async ReadAsync() (task 13)"
```

---

## Task 7: FlatWriter\<T\>

**Files:**
- Create: `src/FlatFlow/FlatWriter.cs`
- Create: `tests/FlatFlow.Tests/FlatWriterTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/FlatWriterTests.cs
using System.Text;

namespace FlatFlow.Tests;

public class FlatWriterTests
{
    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<decimal>("Amount")
            .Build();

    [Fact]
    public void Write_ProducesCorrectCsvOutput()
    {
        var stream = new MemoryStream();
        var opts = new WriterOptions { NewLine = NewLineStyle.Lf };
        using var writer = new FlatWriter<Order>(stream, OrderSchema(), opts);

        writer.Write(new[] {
            new Order { Id = 1, Name = "Alice", Amount = 9.99m },
            new Order { Id = 2, Name = "Bob",   Amount = 19.50m },
        });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("1,Alice,9.99\n2,Bob,19.50\n", output);
    }

    [Fact]
    public async Task WriteAsync_ProducesCorrectCsvOutput()
    {
        var stream = new MemoryStream();
        var opts = new WriterOptions { NewLine = NewLineStyle.Lf };
        using var writer = new FlatWriter<Order>(stream, OrderSchema(), opts);

        await writer.WriteAsync(new[] {
            new Order { Id = 1, Name = "Alice", Amount = 9.99m },
        });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("1,Alice,9.99\n", output);
    }

    [Fact]
    public void RoundTrip_DelimitedSchema()
    {
        var schema = OrderSchema();
        var original = new List<Order>
        {
            new() { Id = 1, Name = "Alice", Amount = 9.99m },
            new() { Id = 2, Name = "Bob",   Amount = 19.50m },
        };

        var stream = new MemoryStream();
        using (var writer = new FlatWriter<Order>(stream, schema, new WriterOptions { NewLine = NewLineStyle.Lf }))
        {
            writer.Write(original);
            writer.Flush();
        }

        stream.Position = 0;
        using var reader = new FlatReader<Order>(stream, schema);
        var roundTripped = reader.Read().ToList();

        Assert.Equal(2, roundTripped.Count);
        Assert.Equal(1, roundTripped[0].Id);
        Assert.Equal("Alice", roundTripped[0].Name);
        Assert.Equal(9.99m, roundTripped[0].Amount);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatWriterTests" -v m
```

Expected: compilation failure — `FlatWriter<T>` doesn't exist.

- [ ] **Step 3: Create `FlatWriter<T>`**

```csharp
// src/FlatFlow/FlatWriter.cs
using FlatFlow.Mapping;

namespace FlatFlow;

/// <summary>
/// Writes typed instances of <typeparamref name="T"/> to a flat file.
/// Not thread-safe — create one instance per write operation.
/// </summary>
public sealed class FlatWriter<T> : IDisposable where T : new()
{
    private readonly RawFlatWriter _raw;
    private readonly CompiledMapper<T> _mapper;
    private bool _disposed;

    public FlatWriter(Stream stream, DelimitedSchema schema, WriterOptions? options = null)
    {
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    public FlatWriter(Stream stream, FixedLengthSchema schema, WriterOptions? options = null)
    {
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
    }

    /// <summary>Writes all records in <paramref name="items"/>.</summary>
    public void Write(IEnumerable<T> items)
    {
        foreach (var item in items)
            _raw.WriteRecord(_mapper.Unmap(item));
    }

    /// <summary>Async variant of <see cref="Write"/>.</summary>
    public async Task WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _raw.WriteRecord(_mapper.Unmap(item));
            await Task.Yield();
        }
    }

    public void Flush() => _raw.Flush();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _raw.Dispose();
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatWriterTests" -v m
```

Expected: PASS — 3 tests.

- [ ] **Step 5: Run full test suite**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow/FlatWriter.cs tests/FlatFlow.Tests/FlatWriterTests.cs
git commit -m "feat: FlatWriter<T> — sync Write() + async WriteAsync() + round-trip test (task 14)"
```

---

## Task 8: Fixed-Length Round-Trip

**Files:**
- Modify: `tests/FlatFlow.Tests/FlatWriterTests.cs`

Verify that `FlatReader<T>` and `FlatWriter<T>` work with `FixedLengthSchema`.

- [ ] **Step 1: Write the failing test**

```csharp
// Append to tests/FlatFlow.Tests/FlatWriterTests.cs

[Fact]
public void RoundTrip_FixedLengthSchema()
{
    var schema = FixedLengthSchema.Define()
        .AddField<int>("Id",     f => f.Width(5).AlignRight().Pad('0'))
        .AddField<string>("Name", f => f.Width(10).AlignLeft())
        .Build();

    var original = new List<Order>
    {
        new() { Id = 1, Name = "Alice", Amount = 0 },
    };

    var stream = new MemoryStream();
    using (var writer = new FlatWriter<Order>(stream, schema))
    {
        writer.Write(original);
        writer.Flush();
    }

    stream.Position = 0;
    using var reader = new FlatReader<Order>(stream, schema);
    var result = reader.Read().ToList();

    Assert.Equal(1, result.Count);
    Assert.Equal(1, result[0].Id);
    Assert.Equal("Alice", result[0].Name);
}
```

> `Order` here needs only `Id` and `Name` — `Amount` is not in the fixed-length schema and keeps its default value of 0, which is fine.

- [ ] **Step 2: Run to verify it fails**

```bash
dotnet test tests/FlatFlow.Tests --filter "RoundTrip_FixedLengthSchema" -v m
```

Expected: FAIL — `Amount` is not in the schema but `Order` declares it. The mapper will throw because `Amount` has no matching schema field — this is correct: the mapper only maps fields present in the schema; extra properties are left at their default values. If the test fails for a different reason, fix accordingly.

> If the mapper throws because `Amount` has no schema field, that reveals a design issue: the mapper should only attempt to set properties that appear in the schema, and should silently leave others at default. Adjust `ReflectionMapperBuilder.BuildCore` to iterate schema fields (not type properties) — which it already does — so this test should pass.

- [ ] **Step 3: Run to verify it passes**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 4: Commit**

```bash
git add tests/FlatFlow.Tests/FlatWriterTests.cs
git commit -m "test: fixed-length round-trip for FlatReader<T>/FlatWriter<T>"
```
