# FlatFlow — Plan 3: Attributes & Attribute-Based Schema Inference

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Populate `FlatFlow.Attributes` with all attribute definitions and build `AttributeSchemaBuilder` in `FlatFlow` core so that callers can annotate types with `[DelimitedRecord]` / `[FixedLengthRecord]` instead of writing a fluent schema. Wire the inference into `FlatReader<T>` and `FlatWriter<T>` via a no-schema constructor.

**Architecture:** All attribute classes live in `FlatFlow.Attributes` (no logic, no dependency on `FlatFlow`). `AttributeSchemaBuilder` in `FlatFlow` reads those attributes from a `Type` via reflection and produces a `DelimitedSchema` or `FixedLengthSchema`. `FlatReader<T>` gains an `(Stream, ReaderOptions?)` overload that calls `AttributeSchemaBuilder.BuildSchema<T>()` internally — no change to the mapper or tokenizer layers. **Depends on Plan 2** (FlatReader<T>, FlatWriter<T> must already exist).

**Tech Stack:** C# 12, netstandard2.1 / net8.0, xUnit 2.

---

## File Map

```
src/FlatFlow.Attributes/
├── DelimitedRecordAttribute.cs     — [DelimitedRecord(',')] — marks a type as a delimited record
├── FixedLengthRecordAttribute.cs   — [FixedLengthRecord] — marks a type as fixed-length
├── HasHeaderAttribute.cs           — [HasHeader] — enables header-row skip on delimited records
├── FieldAttribute.cs               — [Field(index)] or [Field(index, Width=N, ...)]
├── FieldConverterAttribute.cs      — [FieldConverter(typeof(MyConverter))]
└── FieldIgnoredAttribute.cs        — [FieldIgnored] — excludes a property from the schema

src/FlatFlow/
└── Schema/
    └── AttributeSchemaBuilder.cs   — reads attributes, produces DelimitedSchema or FixedLengthSchema

src/FlatFlow/FlatReader.cs          — add (Stream, ReaderOptions?) constructor
src/FlatFlow/FlatWriter.cs          — add (Stream, WriterOptions?) constructor

tests/FlatFlow.Tests/
├── Schema/
│   └── AttributeSchemaBuilderTests.cs
└── FlatReaderAttributeTests.cs
```

### Project reference

`src/FlatFlow/FlatFlow.csproj` must reference `src/FlatFlow.Attributes/FlatFlow.Attributes.csproj`. Add this in Task 1.

---

## Task 1: Attribute Definitions

**Files:**
- Create: `src/FlatFlow.Attributes/DelimitedRecordAttribute.cs`
- Create: `src/FlatFlow.Attributes/FixedLengthRecordAttribute.cs`
- Create: `src/FlatFlow.Attributes/HasHeaderAttribute.cs`
- Create: `src/FlatFlow.Attributes/FieldAttribute.cs`
- Create: `src/FlatFlow.Attributes/FieldConverterAttribute.cs`
- Create: `src/FlatFlow.Attributes/FieldIgnoredAttribute.cs`
- Modify: `src/FlatFlow/FlatFlow.csproj`
- Modify: `tests/FlatFlow.Tests/FlatFlow.Tests.csproj`

- [ ] **Step 1: Add project reference from FlatFlow → FlatFlow.Attributes**

```bash
dotnet add src/FlatFlow/FlatFlow.csproj reference src/FlatFlow.Attributes/FlatFlow.Attributes.csproj
dotnet add tests/FlatFlow.Tests/FlatFlow.Tests.csproj reference src/FlatFlow.Attributes/FlatFlow.Attributes.csproj
```

- [ ] **Step 2: Create `DelimitedRecordAttribute`**

```csharp
// src/FlatFlow.Attributes/DelimitedRecordAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class DelimitedRecordAttribute : Attribute
{
    public DelimitedRecordAttribute(char delimiter = ',')
    {
        Delimiter = delimiter;
    }

    public char Delimiter { get; }
    public char QuoteChar { get; set; } = '"';
    public bool TrimWhitespace { get; set; } = true;
    public string? CommentPrefix { get; set; }
}
```

- [ ] **Step 3: Create `FixedLengthRecordAttribute`**

```csharp
// src/FlatFlow.Attributes/FixedLengthRecordAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class FixedLengthRecordAttribute : Attribute { }
```

- [ ] **Step 4: Create `HasHeaderAttribute`**

```csharp
// src/FlatFlow.Attributes/HasHeaderAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class HasHeaderAttribute : Attribute { }
```

- [ ] **Step 5: Create `FieldAttribute`**

```csharp
// src/FlatFlow.Attributes/FieldAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class FieldAttribute : Attribute
{
    /// <param name="index">1-based field position in the record.</param>
    public FieldAttribute(int index)
    {
        Index = index;
    }

    /// <summary>1-based field position.</summary>
    public int Index { get; }

    // Fixed-length only
    public int Width { get; set; }
    public Alignment Align { get; set; } = Alignment.Left;
    public char Padding { get; set; } = ' ';
}
```

> `Alignment` is defined in `FlatFlow` namespace. To avoid a circular dependency, `FieldAttribute` duplicates the alignment concept using an `int` or a local enum. However, since `FlatFlow.Attributes` must have **no dependency on FlatFlow**, define a local `Alignment` enum in `FlatFlow.Attributes`:

```csharp
// src/FlatFlow.Attributes/FieldAttribute.cs (complete file)
namespace FlatFlow.Attributes;

public enum RecordAlignment { Left, Right }

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class FieldAttribute : Attribute
{
    public FieldAttribute(int index) => Index = index;

    /// <summary>1-based field position.</summary>
    public int Index { get; }

    // Fixed-length only
    public int Width { get; set; }
    public RecordAlignment Align { get; set; } = RecordAlignment.Left;
    public char Padding { get; set; } = ' ';
}
```

- [ ] **Step 6: Create `FieldConverterAttribute`**

```csharp
// src/FlatFlow.Attributes/FieldConverterAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class FieldConverterAttribute : Attribute
{
    /// <param name="converterType">
    /// Must implement <c>ITypeConverter&lt;T&gt;</c> where T matches the property type.
    /// Must have a public parameterless constructor.
    /// </param>
    public FieldConverterAttribute(Type converterType)
    {
        ConverterType = converterType;
    }

    public Type ConverterType { get; }
}
```

- [ ] **Step 7: Create `FieldIgnoredAttribute`**

```csharp
// src/FlatFlow.Attributes/FieldIgnoredAttribute.cs
namespace FlatFlow.Attributes;

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class FieldIgnoredAttribute : Attribute { }
```

- [ ] **Step 8: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.Attributes/FlatFlow.Attributes.csproj
```

Expected: Build succeeds, 0 errors.

- [ ] **Step 9: Commit**

```bash
git add src/FlatFlow.Attributes/ src/FlatFlow/FlatFlow.csproj tests/FlatFlow.Tests/FlatFlow.Tests.csproj
git commit -m "feat: FlatFlow.Attributes — attribute definitions (task 15)"
```

---

## Task 2: AttributeSchemaBuilder — Delimited

**Files:**
- Create: `src/FlatFlow/Schema/AttributeSchemaBuilder.cs`
- Create: `tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs
using FlatFlow.Attributes;

namespace FlatFlow.Tests.Schema;

public class AttributeSchemaBuilderTests
{
    [DelimitedRecord(',')]
    [HasHeader]
    private sealed class DelimitedOrder
    {
        [Field(1)] public int Id { get; set; }
        [Field(2)] public string Name { get; set; } = "";
        [Field(3)] public decimal Amount { get; set; }
        [FieldIgnored] public string Internal { get; set; } = "";
    }

    [Fact]
    public void BuildDelimitedSchema_ReadsDelimiterAndHeader()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        Assert.Equal(',', schema.Delimiter);
        Assert.True(schema.HasHeader);
    }

    [Fact]
    public void BuildDelimitedSchema_FieldsAreInIndexOrder()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        Assert.Equal(3, schema.Fields.Count(f => !f.IsIgnored));
        Assert.Equal("Id",     schema.Fields[0].Name);
        Assert.Equal("Name",   schema.Fields[1].Name);
        Assert.Equal("Amount", schema.Fields[2].Name);
    }

    [Fact]
    public void BuildDelimitedSchema_IgnoredPropertyBecomesIgnoredField()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        // FieldIgnored properties are not added to the schema at all
        Assert.DoesNotContain(schema.Fields, f => f.Name == "Internal");
    }

    [Fact]
    public void BuildSchema_ThrowsIfNoRecordAttribute()
    {
        var ex = Assert.Throws<FlatFlowException>(
            () => AttributeSchemaBuilder.BuildDelimited<string>());
        Assert.Contains("DelimitedRecordAttribute", ex.Message);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~AttributeSchemaBuilderTests" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Create `AttributeSchemaBuilder` — delimited path**

```csharp
// src/FlatFlow/Schema/AttributeSchemaBuilder.cs
using System.Reflection;
using FlatFlow.Attributes;

namespace FlatFlow;

/// <summary>
/// Builds <see cref="DelimitedSchema"/> or <see cref="FixedLengthSchema"/> by reading
/// <see cref="FlatFlow.Attributes"/> annotations from a type.
/// </summary>
public static class AttributeSchemaBuilder
{
    /// <summary>
    /// Builds a <see cref="DelimitedSchema"/> from <typeparamref name="T"/>'s attributes.
    /// <typeparamref name="T"/> must carry <see cref="DelimitedRecordAttribute"/>.
    /// </summary>
    public static DelimitedSchema BuildDelimited<T>()
    {
        var type = typeof(T);
        var rec = type.GetCustomAttribute<DelimitedRecordAttribute>()
            ?? throw new FlatFlowException(
                $"Type '{type.Name}' is missing [DelimitedRecordAttribute]. " +
                $"Annotate the class with [DelimitedRecord(delimiter)] or pass a schema explicitly.");

        bool hasHeader = type.GetCustomAttribute<HasHeaderAttribute>() is not null;

        var builder = DelimitedSchema.Define(o =>
        {
            o.Delimiter(rec.Delimiter);
            o.Quote(rec.QuoteChar);
            if (rec.TrimWhitespace == false) o.NoTrimming();
            if (rec.CommentPrefix is not null) o.Comment(rec.CommentPrefix);
            if (hasHeader) o.HasHeader();
        });

        foreach (var prop in CollectFieldProperties(type))
        {
            var fieldAttr = prop.GetCustomAttribute<FieldAttribute>()!;
            var convAttr  = prop.GetCustomAttribute<FieldConverterAttribute>();
            object? converter = convAttr is not null
                ? Activator.CreateInstance(convAttr.ConverterType)
                : null;

            builder.AddField(prop.PropertyType, prop.Name, converter);
        }

        return builder.Build();
    }

    /// <summary>
    /// Builds a <see cref="FixedLengthSchema"/> from <typeparamref name="T"/>'s attributes.
    /// <typeparamref name="T"/> must carry <see cref="FixedLengthRecordAttribute"/>.
    /// </summary>
    public static FixedLengthSchema BuildFixedLength<T>()
    {
        var type = typeof(T);
        _ = type.GetCustomAttribute<FixedLengthRecordAttribute>()
            ?? throw new FlatFlowException(
                $"Type '{type.Name}' is missing [FixedLengthRecordAttribute]. " +
                $"Annotate the class with [FixedLengthRecord] or pass a schema explicitly.");

        var builder = FixedLengthSchema.Define();

        foreach (var prop in CollectFieldProperties(type))
        {
            var fieldAttr = prop.GetCustomAttribute<FieldAttribute>()!;
            var convAttr  = prop.GetCustomAttribute<FieldConverterAttribute>();
            object? converter = convAttr is not null
                ? Activator.CreateInstance(convAttr.ConverterType)
                : null;

            if (fieldAttr.Width <= 0)
                throw new FlatFlowException(
                    $"Property '{type.Name}.{prop.Name}' has [Field(Width=0)]. " +
                    $"Fixed-length fields must specify a positive Width.");

            var align = fieldAttr.Align == RecordAlignment.Right
                ? Alignment.Right
                : Alignment.Left;

            builder.AddField(prop.PropertyType, prop.Name,
                fieldAttr.Width, align, fieldAttr.Padding, converter);
        }

        return builder.Build();
    }

    // Returns properties with [Field] in ascending [Field].Index order.
    // Properties with [FieldIgnored] are excluded entirely.
    private static IEnumerable<PropertyInfo> CollectFieldProperties(Type type)
    {
        return type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetCustomAttribute<FieldIgnoredAttribute>() is null
                     && p.GetCustomAttribute<FieldAttribute>() is not null)
            .OrderBy(p => p.GetCustomAttribute<FieldAttribute>()!.Index);
    }
}
```

> `DelimitedSchemaBuilder.AddField` and `FixedLengthSchemaBuilder.AddField` currently only exist as generic methods (`AddField<T>`). We need non-generic overloads that accept `Type`. Add them in the next step.

- [ ] **Step 4: Add `Type`-based `AddField` overloads to `DelimitedSchemaBuilder` and `FixedLengthSchemaBuilder`**

In `src/FlatFlow/Schema/DelimitedSchema.cs`, add inside `DelimitedSchemaBuilder`:

```csharp
/// <summary>Used by <see cref="AttributeSchemaBuilder"/> — field type resolved at runtime.</summary>
internal DelimitedSchemaBuilder AddField(Type fieldType, string name, object? converter)
{
    _fields.Add(new FieldDescriptor(
        index: _nextIndex++,
        name: name,
        fieldType: fieldType,
        isIgnored: false,
        converter: converter));
    return this;
}
```

In `src/FlatFlow/Schema/FixedLengthSchema.cs`, add inside `FixedLengthSchemaBuilder`:

```csharp
/// <summary>Used by <see cref="AttributeSchemaBuilder"/>.</summary>
internal FixedLengthSchemaBuilder AddField(
    Type fieldType, string name, int width, Alignment align, char padding, object? converter)
{
    var opts = new FixedLengthFieldOptions();
    opts.Width(width);
    if (align == Alignment.Right) opts.AlignRight(); else opts.AlignLeft();
    opts.Pad(padding);
    if (converter is not null) opts.UseConverterUntyped(converter);
    _drafts.Add(new FieldDescriptorDraft(name, fieldType, IsIgnored: false, opts));
    return this;
}
```

And add `UseConverterUntyped` to `FixedLengthFieldOptions` (and `DelimitedFieldOptions`) for the untyped converter path:

```csharp
// In FixedLengthFieldOptions
internal FixedLengthFieldOptions UseConverterUntyped(object converter)
{
    Converter = converter;
    return this;
}
```

```csharp
// In DelimitedFieldOptions
internal DelimitedFieldOptions UseConverterUntyped(object converter)
{
    Converter = converter;
    return this;
}
```

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~AttributeSchemaBuilderTests" -v m
```

Expected: PASS — 4 tests.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow/Schema/AttributeSchemaBuilder.cs src/FlatFlow/Schema/DelimitedSchema.cs src/FlatFlow/Schema/FixedLengthSchema.cs tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs
git commit -m "feat: AttributeSchemaBuilder — delimited + fixed-length schema from attributes (task 16)"
```

---

## Task 3: AttributeSchemaBuilder — Fixed-Length

**Files:**
- Modify: `tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs

[FixedLengthRecord]
private sealed class Transaction
{
    [Field(1, Width = 5, Align = RecordAlignment.Right, Padding = '0')] public int Id { get; set; }
    [Field(2, Width = 20)] public string Description { get; set; } = "";
}

[Fact]
public void BuildFixedLengthSchema_ReadsWidthAndAlignment()
{
    var schema = AttributeSchemaBuilder.BuildFixedLength<Transaction>();
    Assert.Equal(2, schema.Fields.Count);
    Assert.Equal(5, schema.Fields[0].Width);
    Assert.Equal(Alignment.Right, schema.Fields[0].Alignment);
    Assert.Equal('0', schema.Fields[0].PaddingChar);
    Assert.Equal(20, schema.Fields[1].Width);
}

[Fact]
public void BuildFixedLengthSchema_ThrowsIfWidthMissing()
{
    // A type with [Field] but no Width set (defaults to 0) should throw
    var ex = Assert.Throws<FlatFlowException>(
        () => AttributeSchemaBuilder.BuildFixedLength<NoWidthRecord>());
    Assert.Contains("Width", ex.Message);
}

[FixedLengthRecord]
private sealed class NoWidthRecord
{
    [Field(1)] public int Id { get; set; }  // Width defaults to 0 — invalid
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~AttributeSchemaBuilderTests" -v m
```

Expected: FAIL — `BuildFixedLength_*` tests fail because `BuildFixedLength<T>` is not yet handling this path fully, or the `Alignment` mapping is wrong.

- [ ] **Step 3: Run all tests to verify no regressions**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All new tests pass, prior tests still pass.

- [ ] **Step 4: Commit**

```bash
git add tests/FlatFlow.Tests/Schema/AttributeSchemaBuilderTests.cs
git commit -m "test: fixed-length attribute schema tests"
```

---

## Task 4: FlatReader\<T\> and FlatWriter\<T\> — Attribute-Based Constructors

**Files:**
- Modify: `src/FlatFlow/FlatReader.cs`
- Modify: `src/FlatFlow/FlatWriter.cs`
- Create: `tests/FlatFlow.Tests/FlatReaderAttributeTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/FlatReaderAttributeTests.cs
using System.Text;
using FlatFlow.Attributes;

namespace FlatFlow.Tests;

public class FlatReaderAttributeTests
{
    private static Stream Csv(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    [DelimitedRecord(',')]
    private sealed class Product
    {
        [Field(1)] public int Id { get; set; }
        [Field(2)] public string Name { get; set; } = "";
        [FieldIgnored] public string Scratch { get; set; } = "";
    }

    [Fact]
    public void FlatReader_NoSchema_UsesAttributes()
    {
        using var reader = new FlatReader<Product>(Csv("1,Widget\n2,Gadget"));
        var list = reader.Read().ToList();
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Widget", list[0].Name);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public void FlatWriter_NoSchema_UsesAttributes()
    {
        var stream = new MemoryStream();
        using var writer = new FlatWriter<Product>(stream, new WriterOptions { NewLine = NewLineStyle.Lf });
        writer.Write(new[] { new Product { Id = 3, Name = "Thing" } });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("3,Thing\n", output);
    }

    [Fact]
    public void FlatReader_ThrowsIfNoAttributeAndNoSchema()
    {
        var ex = Assert.Throws<FlatFlowException>(() => new FlatReader<string>(Csv("hello")));
        Assert.Contains("DelimitedRecordAttribute", ex.Message);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderAttributeTests" -v m
```

Expected: compilation failure — no-schema constructors don't exist.

- [ ] **Step 3: Add attribute-based constructors to `FlatReader<T>`**

```csharp
// Add these constructors to src/FlatFlow/FlatReader.cs

/// <summary>
/// Constructs a reader using the schema derived from attributes on <typeparamref name="T"/>.
/// <typeparamref name="T"/> must carry <see cref="DelimitedRecordAttribute"/> or
/// <see cref="FixedLengthRecordAttribute"/>.
/// </summary>
public FlatReader(Stream stream, ReaderOptions? options = null)
{
    _opts = options ?? ReaderOptions.Default;
    var (raw, mapper) = ResolveFromAttributes(stream);
    _raw    = raw;
    _mapper = mapper;
}

private static (RawFlatReader raw, CompiledMapper<T> mapper) ResolveFromAttributes(Stream stream)
{
    var opts = ReaderOptions.Default;
    var type = typeof(T);

    if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<T>();
        return (new RawFlatReader(stream, schema, opts),
                ReflectionMapperBuilder.Build<T>(schema));
    }

    if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
    {
        var schema = AttributeSchemaBuilder.BuildFixedLength<T>();
        return (new RawFlatReader(stream, schema, opts),
                ReflectionMapperBuilder.Build<T>(schema));
    }

    throw new FlatFlowException(
        $"Type '{type.Name}' carries neither [DelimitedRecordAttribute] nor [FixedLengthRecordAttribute]. " +
        $"Annotate the class or pass a schema explicitly.");
}
```

> The `ResolveFromAttributes` helper uses `System.Reflection` — add `using System.Reflection;` at top of `FlatReader.cs`.

- [ ] **Step 4: Add attribute-based constructor to `FlatWriter<T>`**

```csharp
// Add to src/FlatFlow/FlatWriter.cs

/// <summary>
/// Constructs a writer using the schema derived from attributes on <typeparamref name="T"/>.
/// </summary>
public FlatWriter(Stream stream, WriterOptions? options = null)
{
    var type = typeof(T);

    if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<T>();
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
        return;
    }

    if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
    {
        var schema = AttributeSchemaBuilder.BuildFixedLength<T>();
        _raw    = new RawFlatWriter(stream, schema, options);
        _mapper = ReflectionMapperBuilder.Build<T>(schema);
        return;
    }

    throw new FlatFlowException(
        $"Type '{type.Name}' carries neither [DelimitedRecordAttribute] nor [FixedLengthRecordAttribute]. " +
        $"Annotate the class or pass a schema explicitly.");
}
```

> Add `using System.Reflection;` at top of `FlatWriter.cs`.

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FlatReaderAttributeTests" -v m
```

Expected: PASS — 3 tests.

- [ ] **Step 6: Run full test suite**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/FlatReader.cs src/FlatFlow/FlatWriter.cs tests/FlatFlow.Tests/FlatReaderAttributeTests.cs
git commit -m "feat: FlatReader<T>/FlatWriter<T> — attribute-based constructors (task 17)"
```

---

## Task 5: Custom Field Converter via [FieldConverter]

**Files:**
- Modify: `tests/FlatFlow.Tests/FlatReaderAttributeTests.cs`

Verify that `[FieldConverter(typeof(...))]` is respected.

- [ ] **Step 1: Write the failing test**

```csharp
// Append to tests/FlatFlow.Tests/FlatReaderAttributeTests.cs

// A converter that prepends "X-" when formatting
private sealed class PrefixedStringConverter : ITypeConverter<string>
{
    public string Parse(ReadOnlySpan<char> span) => new string(span).TrimStart('X', '-');
    public int Format(string value, Span<char> destination)
    {
        var result = "X-" + value;
        result.AsSpan().CopyTo(destination);
        return result.Length;
    }
    public int MaxFormattedLength => 102;
}

[DelimitedRecord(',')]
private sealed class TaggedProduct
{
    [Field(1)] public int Id { get; set; }
    [Field(2), FieldConverter(typeof(PrefixedStringConverter))]
    public string Code { get; set; } = "";
}

[Fact]
public void FlatReader_FieldConverterAttribute_UsedForParsing()
{
    using var reader = new FlatReader<TaggedProduct>(Csv("1,X-ABC"));
    var list = reader.Read().ToList();
    Assert.Equal("ABC", list[0].Code); // PrefixedStringConverter strips "X-"
}

[Fact]
public void FlatWriter_FieldConverterAttribute_UsedForFormatting()
{
    var stream = new MemoryStream();
    using var writer = new FlatWriter<TaggedProduct>(stream, new WriterOptions { NewLine = NewLineStyle.Lf });
    writer.Write(new[] { new TaggedProduct { Id = 1, Code = "ABC" } });
    writer.Flush();

    stream.Position = 0;
    string output = new StreamReader(stream).ReadToEnd();
    Assert.Equal("1,X-ABC\n", output); // PrefixedStringConverter adds "X-"
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FieldConverterAttribute" -v m
```

Expected: FAIL — converter instantiation via `Activator.CreateInstance` works but the schema passes the untyped instance; verify the mapper correctly uses it.

- [ ] **Step 3: Run all tests**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass (the converter path was implemented in Task 2's `AttributeSchemaBuilder` and is already exercised here). If tests fail, check that `FieldConverter<T>` correctly invokes the custom converter passed to the schema.

- [ ] **Step 4: Commit**

```bash
git add tests/FlatFlow.Tests/FlatReaderAttributeTests.cs
git commit -m "test: [FieldConverter] attribute round-trip for parse + format"
```
