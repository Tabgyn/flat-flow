# FlatFlow — Design Specification

**Date:** 2026-04-11
**Status:** Approved

---

## Overview

FlatFlow is a .NET library for reading and writing fixed-length and delimited flat files. Its primary goals are high performance, low memory allocation, ease of use, and broad configurability. It differentiates from existing libraries (FileHelpers, CsvHelper, FlatFiles) by combining span-based zero-allocation parsing, source generator-driven AOT-safe mapping, and a clean three-layer architecture that callers can tap at any level.

---

## Target Frameworks

| TFM | Purpose |
|---|---|
| `netstandard2.1` | Base — .NET Core 3.0+, .NET 5–7, Mono 6.4+, Xamarin, Unity 2021.2+ |
| `net8.0` | Enhanced — source generators, `SearchValues<T>`, `System.IO.Pipelines` |
| `net9.0`+ | Progressive enhancement — `ref struct` interfaces, future APIs |

**.NET Framework is explicitly not supported.**

---

## Package Structure

| Package | Contents | Consumers |
|---|---|---|
| `FlatFlow` | Core runtime: tokenizers, schema, converters, reflection-based mapper | All callers |
| `FlatFlow.Attributes` | Attribute definitions only — no logic | Callers using attribute-based schemas |
| `FlatFlow.SourceGenerators` | Roslyn incremental generator — build-time only (`PrivateAssets="all"`) | Callers opting into generated readers/writers |
| `FlatFlow.Pipelines` | `System.IO.Pipelines`-backed reader/writer — `net8.0`+ only | High-throughput server scenarios |

`FlatFlow.SourceGenerators` ships no runtime DLL to end users.

---

## Architecture

Three independently usable public layers, with a hierarchical reader/writer sitting alongside Layer 3:

```
┌──────────────────────────────┬─────────────────────────────────────────┐
│  Layer 3: Object Mapper      │  Hierarchical Reader/Writer             │
│  FlatReader<T>               │  HierarchicalFlatReader                 │
│  FlatWriter<T>               │  HierarchicalFlatWriter                 │
│  (reflection or generated)   │  (FileLayout, groups, sequence rules)   │
├──────────────────────────────┴─────────────────────────────────────────┤
│  Layer 2: Schema + Type Converter                                       │
│  Schema, FieldDescriptor, ITypeConverter<T>                             │
├─────────────────────────────────────────────────────────────────────────┤
│  Layer 1: Raw Tokenizer                                                 │
│  RawFlatReader / RawFlatWriter — returns ReadOnlySpan<char> fields      │
│  DelimitedTokenizer / FixedLengthTokenizer                              │
└─────────────────────────────────────────────────────────────────────────┘
                       TextReader / PipeReader
```

Callers may use any layer directly. Each layer is public, documented, and independently testable. Source generators target Layer 3, replacing the reflection-based mapper with compile-time-generated code. `HierarchicalFlatReader` / `HierarchicalFlatWriter` use all three layers internally and add sequence validation, cardinality rules, and group assembly on top.

---

## API Design

### Attribute-Based (FlatFlow.Attributes)

```csharp
// Delimited record
[DelimitedRecord(delimiter: ',')]
[HasHeader]
public class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string Name { get; set; }
    [Field(3), FieldConverter(typeof(IsoDateConverter))] public DateTime CreatedAt { get; set; }
    [FieldIgnored] public string Internal { get; set; }
}

// Fixed-length record
[FixedLengthRecord]
public class Transaction
{
    [Field(1, Width = 10, Align = Alignment.Right, Padding = '0')] public int Id { get; set; }
    [Field(2, Width = 30, Align = Alignment.Left)]                  public string Description { get; set; }
    [Field(3, Width = 8)]                                           public DateTime Date { get; set; }
}
```

### Fluent Builder (FlatFlow core)

```csharp
// Delimited schema
var schema = DelimitedSchema.Define(opts => opts.Delimiter(',').HasHeader())
    .AddField<int>("Id")
    .AddField<string>("Name")
    .AddField<DateTime>("CreatedAt", f => f.UseConverter(new IsoDateConverter()));

// Fixed-length schema
var schema = FixedLengthSchema.Define()
    .AddField<int>("Id",             f => f.Width(10).AlignRight().Pad('0'))
    .AddField<string>("Description", f => f.Width(30).AlignLeft())
    .AddField<DateTime>("Date",      f => f.Width(8));
```

### Layer 3 — Typed Reader/Writer

```csharp
// Attribute-based: schema derived from [DelimitedRecord] / [FixedLengthRecord] on T
using var reader = new FlatReader<Order>(stream, ReaderOptions.Default);

// Fluent schema: schema passed explicitly
var schema = DelimitedSchema.Define(opts => opts.Delimiter(',')).AddField<int>("Id")...;
using var reader = new FlatReader<Order>(stream, schema, ReaderOptions.Default);

// Reading (sync-first, async overlay)
foreach (var order in reader.Read()) { }
await foreach (var order in reader.ReadAsync()) { }

// Writing
using var writer = new FlatWriter<Order>(stream, WriterOptions.Default);
writer.Write(orders);
await writer.WriteAsync(orders);

// Collect errors instead of throwing
var options = new ReaderOptions { OnError = err => ErrorAction.Collect };
using var reader = new FlatReader<Order>(stream, options);
var orders = reader.Read().ToList();
IReadOnlyList<FlatFlowError> errors = reader.Errors; // available after reading completes

// Unified per-record result stream — success and error in one loop
using var reader = new FlatReader<Order>(stream);
foreach (var result in reader.ReadResults())
{
    if (result.IsSuccess)
        db.Insert(result.Value, status: "Success", error: null);
    else
        db.Insert(status: "Error", error: result.Error.Message, rawLine: result.Error.RawLine);
}

// Async variant
await foreach (var result in reader.ReadResultsAsync()) { }
```

### FlatFlowResult\<T\>

A lightweight per-record discriminated union — every record in the file produces either a value or an error, never silently discarded.

```csharp
public readonly struct FlatFlowResult<T>
{
    public bool IsSuccess { get; }
    public T Value { get; }           // valid when IsSuccess == true
    public FlatFlowError? Error { get; } // valid when IsSuccess == false

    // Convenience
    public void Deconstruct(out bool isSuccess, out T value, out FlatFlowError? error);
}
```

`ReadResults<T>()` / `ReadResultsAsync<T>()` never throw on record-level errors — every failure becomes a `FlatFlowResult<T>` with `IsSuccess == false`. Schema-level errors (malformed schema, wrong TFM) still throw before iteration begins.

`ReadResults` ignores `ReaderOptions.OnError` — the result stream is the error channel. Setting both is a compile-time warning from the source generator and a runtime `InvalidOperationException` when using the reflection path.

### FileLayout & Hierarchical Reader/Writer

For files with multiple record types arranged in a defined sequence — file/batch headers, detail records, and trailers — `FileLayout` describes the structure and `HierarchicalFlatReader` enforces and assembles it.

**Defining a layout:**

```csharp
var layout = FileLayout.Define()
    .Record<FileHeader>(r => r
        .Optional()
        .IdentifiedBy(line => line[0] == '0'))
    .Group(g => g
        .Optional().Many()           // 0 or more batches
        .Record<BatchHeader>(r => r
            .Optional()
            .IdentifiedBy(line => line[0] == '1'))
        .Record<InitialBatch>(r => r
            .Optional().Many()
            .IdentifiedBy(line => line[0] == '2'))
        .Record<Detail>(r => r
            .Required().Many()       // at least one detail per batch
            .IdentifiedBy(line => line[0] == '3'))
        .Record<FinalBatch>(r => r
            .Optional().Many()
            .IdentifiedBy(line => line[0] == '4'))
        .Record<BatchTrailer>(r => r
            .Optional()
            .IdentifiedBy(line => line[0] == '5')))
    .Record<FileTrailer>(r => r
        .Optional()
        .IdentifiedBy(line => line[0] == '9'));
```

**Aggregated reading** (loads full hierarchy into memory):

```csharp
using var reader = new HierarchicalFlatReader(stream, layout);
FileResult result = reader.Read();

result.Header              // FileHeader?
result.Groups              // IReadOnlyList<BatchGroup>
result.Groups[0].Header    // BatchHeader?
result.Groups[0].Details   // IReadOnlyList<Detail>
result.Groups[0].Trailer   // BatchTrailer?
result.Trailer             // FileTrailer?
result.Errors              // IReadOnlyList<FlatFlowError> — all collected errors, ordered by line number
result.HasErrors           // bool convenience property
```

**FileResult structure:**

```csharp
public class FileResult
{
    public T? Get<T>() where T : class;                    // file-level single records
    public IReadOnlyList<GroupResult> Groups { get; }
    public IReadOnlyList<FlatFlowError> Errors { get; }    // all errors from all categories
    public bool HasErrors { get; }
}

public class GroupResult
{
    public int GroupIndex { get; }
    public T? Get<T>() where T : class;                    // group-level single records
    public IReadOnlyList<T> GetMany<T>() where T : class;  // multi-records (details, etc.)
    public IReadOnlyList<FlatFlowError> Errors { get; }    // errors scoped to this group
}
```

Every `FlatFlowError` in `FileResult.Errors` carries:
- `LineNumber` — 1-based line in the source file
- `RecordType` — name of the record type being processed (e.g., `"Detail"`)
- `GroupIndex` — which group the error occurred in (`null` for file-level records)
- `FieldName` — field being parsed when the error occurred (`null` for sequence/validation errors)
- `RawLine` — full raw line as `string`
- `RawValue` — raw field value as `string` (for parse/conversion errors)
- `Category` — `Parse`, `Conversion`, `Sequence`, `Validation`, `UnknownRecord`
- `Message` — human-readable description
- `InnerException` — original exception if applicable

**Streaming reading** (large files — yields records one at a time, tagged by type):

```csharp
using var reader = new HierarchicalFlatReader(stream, layout);
foreach (var entry in reader.ReadFlattened())
{
    switch (entry)
    {
        case FlatEntry<FileHeader> h:  ...; break;
        case FlatEntry<BatchHeader> b: ...; break;
        case FlatEntry<Detail> d:      ...; break;
        case FlatEntry<FileTrailer> t: ...; break;
    }
}

// Async
await foreach (var entry in reader.ReadFlattenedAsync()) { }
```

**Writing a hierarchical file:**

```csharp
using var writer = new HierarchicalFlatWriter(stream, layout);
writer.Write(w =>
{
    w.Write(new FileHeader { ... });
    foreach (var batch in batches)
    {
        w.BeginGroup();
        w.Write(new BatchHeader { ... });
        foreach (var detail in batch.Details)
            w.Write(detail);
        w.Write(new BatchTrailer { ... });
        w.EndGroup();
    }
    w.Write(new FileTrailer { ... });
});
```

**Cardinality rules:**

| Declaration | Meaning |
|---|---|
| `.Required()` | Exactly one — missing record is a `FlatFlowException` |
| `.Optional()` | Zero or one |
| `.Required().Many()` | One or more |
| `.Optional().Many()` | Zero or more |

**Record identification:**

Records are identified per line via a predicate over the raw line as `ReadOnlySpan<char>`. Identification runs before any field parsing — zero allocation.

**LayoutOptions — error handling:**

Every error category is independently configurable. All default to `ErrorAction.Throw`.

```csharp
public class LayoutOptions
{
    // Record-level parse / type conversion errors
    public Func<FlatFlowError, ErrorAction>? OnRecordError { get; init; }
    // Line matched no record type in the layout
    public Func<FlatFlowError, ErrorAction>? OnUnknownRecord { get; init; }
    // Record appeared outside its expected position in the sequence
    public Func<FlatFlowError, ErrorAction>? OnSequenceViolation { get; init; }
    // ctx.AddError() called in a lifecycle hook, or hook threw FlatFlowValidationException
    public Func<FlatFlowError, ErrorAction>? OnValidationError { get; init; }

    // Convenience: sets all handlers to Collect — reads the entire file regardless of errors
    public static readonly LayoutOptions AuditMode = new()
    {
        OnRecordError       = _ => ErrorAction.Collect,
        OnUnknownRecord     = _ => ErrorAction.Collect,
        OnSequenceViolation = _ => ErrorAction.Collect,
        OnValidationError   = _ => ErrorAction.Collect,
    };
}
```

**Audit mode — full file read with error report:**

```csharp
using var reader = new HierarchicalFlatReader(stream, layout, LayoutOptions.AuditMode);
FileResult result = reader.Read(); // always reads the entire file

if (result.HasErrors)
{
    foreach (var error in result.Errors) // ordered by LineNumber
    {
        Console.WriteLine(
            $"Line {error.LineNumber} [{error.Category}] [{error.RecordType}] " +
            $"Field '{error.FieldName}': {error.Message}");
        Console.WriteLine($"  Raw: {error.RawLine}");
    }
    // Present to user, export to CSV, store in DB — all context is available
}
```

**Sequence violations** (e.g., a Detail record appearing before any BatchHeader when one is required) produce a `FlatFlowError` with `Category = Sequence`, routed through `OnSequenceViolation`.

---

### Layer 1 — Raw Reader/Writer

```csharp
// Zero-allocation raw access — fields as ReadOnlySpan<char>
using var raw = new RawFlatReader(stream, schema, ReaderOptions.Default);
foreach (var record in raw.Read())
{
    ReadOnlySpan<char> id   = record[0];
    ReadOnlySpan<char> name = record[1];
    // process without allocating strings
}
```

### Source-Generated API (FlatFlow.SourceGenerators)

```csharp
// Opt in via attributes on a partial class
[GenerateFlatReader]
[GenerateFlatWriter]
[DelimitedRecord(',')]
public partial class Order { ... }

// At compile time, generates:
//   OrderFlatReader  : FlatReaderBase<Order>
//   OrderFlatWriter  : FlatWriterBase<Order>

// Usage — same interface, zero reflection, AOT-safe
using var reader = new OrderFlatReader(stream);
foreach (var order in reader.Read()) { }
```

### Options

```csharp
public class ReaderOptions
{
    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public bool DetectBom { get; init; } = true;
    public string? CommentPrefix { get; init; }
    public Func<FlatFlowError, ErrorAction>? OnError { get; init; } // null = throw
    public int BufferSize { get; init; } = 4096;
}

public class WriterOptions
{
    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public NewLineStyle NewLine { get; init; } = NewLineStyle.Environment;
    public TruncationPolicy FieldTruncation { get; init; } = TruncationPolicy.Throw;
}
```

---

## Supported Format Features

### Delimited

- Custom delimiter character
- Quoted fields (RFC 4180)
- Configurable quote character
- Escaped quotes (`""` or `\"`)
- Multiline fields (newline inside quotes)
- Leading/trailing whitespace trimming per field
- Comment line prefix (e.g., `#`)
- Header row detection and name-based mapping
- BOM detection and encoding handling
- `null` / empty value mapping
- Custom type converters per field
- Ignored fields

### Fixed-Length

- Custom padding character (space, zero, etc.)
- Alignment per field (left / right)
- Truncation policy on write (throw / silent)
- Record type discrimination via marker field → multi-schema files
- Hierarchical / sequenced files via `FileLayout` — headers, groups, detail records, trailers with cardinality and sequence validation
- BOM detection and encoding handling
- `null` / empty value mapping
- Custom type converters per field
- Ignored fields

---

## Internal Implementation

### Layer 1 — Tokenizers

**DelimitedTokenizer**
- State machine parser: `Normal → InQuote → EscapedQuote`
- Operates on `ReadOnlySpan<char>` slices of a pooled `char[]` buffer
- No per-field string allocation in the hot path
- `net8.0+`: uses `SearchValues<char>` for fast delimiter/quote scanning
- Multiline fields: buffer refilled during `InQuote` state

**FixedLengthTokenizer**
- Each field is a `span.Slice(offset, width)` — zero allocation
- Alignment stripping done in-place on the span
- Record type discrimination: marker field selects active schema

**Buffer Management**
- `netstandard2.1`: `ArrayPool<char>.Shared`, refilled from `TextReader`
- `net8.0+` (FlatFlow.Pipelines): `PipeReader`-backed, no copy — buffer ownership stays with the pipe

### Layer 2 — Schema & Type Conversion

**Schema**
- Immutable once built — thread-safe, shareable across readers/writers
- Validated at build time (source generator) or on first use (attribute/fluent path)
- Fixed-length: field widths sum ≤ record width, no overlapping positions
- Delimited: no duplicate field indices or names

**Built-in Type Converters**
All converters implement `ITypeConverter<T>` and operate on `ReadOnlySpan<char>`:
`int`, `long`, `decimal`, `double`, `float`, `bool`, `DateTime`, `DateOnly`, `TimeOnly`, `Guid`, `string`, `char`, enums.

- `net8.0+`: span-native parse overloads (`int.TryParse(span, ...)`)
- `netstandard2.1`: string allocation only where span overloads unavailable

### Layer 3 — Object Mapper

**Reflection path** (default)
- Schema introspected once → compiled `Expression<Func<T>>` for construction and property set
- Cached per type in `ConcurrentDictionary<Type, CompiledMapper<T>>`
- No `Activator.CreateInstance`, no boxing for value types

**Source-generated path**
- Roslyn incremental generator on `[GenerateFlatReader]` / `[GenerateFlatWriter]`
- Generates `partial class OrderFlatReader : FlatReaderBase<Order>`
- Compile-time schema validation: duplicate fields, width mismatches → compiler errors/warnings
- AOT-safe: no reflection, trimmable, compatible with Native AOT and Blazor WASM

### Threading Model

- `FlatReader<T>` / `FlatWriter<T>` / `RawFlatReader` / `RawFlatWriter`: **not thread-safe** — one per operation
- `Schema` instances: **immutable and thread-safe** — build once, share freely
- `ITypeConverter<T>` implementations: must be stateless (documented convention)

---

## Sync / Async Model

- All tokenizer and mapper logic is synchronous
- `ReadAsync()` / `WriteAsync()` wrap sync I/O: `await` only on buffer fills, not on field parsing
- No state machine overhead in the hot (field parsing) path
- `IAsyncEnumerable<T>` returned by async methods — `netstandard2.1`+

---

## Error Handling

| Scenario | Default behavior | Override via |
|---|---|---|
| Parse failure (bad format) | Throw `FlatFlowException` | `ReaderOptions.OnError` |
| Type conversion failure | Throw `FlatFlowException` | `ReaderOptions.OnError` |
| Schema violation at runtime | Throw `FlatFlowException` | Not overridable |
| Schema violation at build time | Compiler error/warning | N/A (source generator) |

`FlatFlowError` carries: record index, field name, field index, raw field value as `string` (copied from the span at error time — acceptable since errors are exceptional), raw line as `string`, inner exception.

`ErrorAction` values:
- `Throw` — rethrow immediately (default)
- `Skip` — discard the offending record and continue
- `Collect` — discard the record, add the error to `FlatReader<T>.Errors` / `RawFlatReader.Errors`, continue reading. Errors are available via the reader after the read completes.

---

## Testing Strategy

### Test Projects

| Project | Purpose |
|---|---|
| `FlatFlow.Tests` | Unit tests — all layers, both formats, all options |
| `FlatFlow.SourceGenerators.Tests` | Generator output snapshots, compile-time diagnostic assertions |
| `FlatFlow.Benchmarks` | BenchmarkDotNet — throughput and allocation tracking |
| `FlatFlow.Integration.Tests` | Real file I/O, encodings, large files, round-trips |

### Unit Test Coverage

- **Tokenizers:** standard fields, quoted/multiline/empty fields, comment lines, BOM, custom chars, error cases (unclosed quotes, length mismatches)
- **Schema & converters:** validation errors, all built-in types, null/empty, culture-invariant formatting, custom converters
- **Object mapper:** attribute and fluent schemas, ignored fields, error handlers, reflection vs. generated output parity
- **Hierarchical reader/writer:** all cardinality combinations (optional/required/many), sequence violation detection, unknown record handling, aggregated vs. streaming output, round-trip write→read

### Source Generator Tests

- Roslyn testing via `Microsoft.CodeAnalysis.CSharp.Testing`
- Snapshot verification via `Verify.SourceGenerators`
- Compile-time diagnostic assertions for invalid schemas
- AOT compatibility via `PublishAot` in CI

### Benchmarks

- MemoryDiagnoser — allocations tracked alongside throughput
- Baselines: CsvHelper, FileHelpers, manual `string.Split`
- Scenarios: 10-field records, 50-field records, 1M record files, raw vs. typed vs. generated paths
- Results committed as markdown artifacts on every release branch

### Integration Tests

- Real files: UTF-8, UTF-16, Latin-1, BOM/no-BOM
- Large file streaming: 500MB file, peak memory assertion
- Round-trip: write → read → assert equality
- Pipelines path re-runs same suite via `FlatFlow.Pipelines`

---

## Performance Targets

| Scenario | Target |
|---|---|
| Delimited read, typed (reflection) | < 150 ns/record |
| Delimited read, raw `Span<char>` | < 50 ns/record |
| Fixed-length read, source-generated | < 30 ns/record |
| Write throughput | Symmetric with read |
| Allocations — raw path | 0 bytes/record |
| Allocations — typed, generated | Object size only |
