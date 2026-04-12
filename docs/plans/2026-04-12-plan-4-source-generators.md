# FlatFlow — Plan 4: Source Generators

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the `FlatFlow.SourceGenerators` Roslyn incremental generator that emits a `partial` typed reader and writer for any type decorated with `[GenerateFlatReader]` / `[GenerateFlatWriter]`. Generated code is AOT-safe (no reflection), and invalid schemas produce compiler errors/warnings rather than runtime exceptions.

**Architecture:** Two marker attributes (`[GenerateFlatReader]`, `[GenerateFlatWriter]`) live in `FlatFlow.Attributes`. The generator project (`FlatFlow.SourceGenerators`) is a Roslyn analyzer/generator referenced with `PrivateAssets="all"` — it ships no runtime DLL to consumers. It contains a `SchemaExtractor` that reads attribute symbols from the type's `INamedTypeSymbol`, a code emitter that produces `OrderFlatReader : FlatReaderBase<Order>`, and an incremental generator that wires them together. `FlatReaderBase<T>` and `FlatWriterBase<T>` live in the `FlatFlow` runtime package and provide the shared iteration scaffolding. **Depends on Plan 3** (attributes and attribute-based schema).

**Tech Stack:** Roslyn incremental generators, `Microsoft.CodeAnalysis.CSharp.Testing`, `Verify.SourceGenerators`, xUnit 2.

---

## File Map

```
src/
├── FlatFlow.Attributes/
│   ├── GenerateFlatReaderAttribute.cs   — marker: emit a generated reader
│   └── GenerateFlatWriterAttribute.cs   — marker: emit a generated writer
├── FlatFlow/
│   ├── FlatReaderBase.cs                — abstract base class for generated readers
│   └── FlatWriterBase.cs                — abstract base class for generated writers
└── FlatFlow.SourceGenerators/
    ├── FlatFlow.SourceGenerators.csproj
    ├── SchemaExtractor.cs               — reads [Field], [DelimitedRecord], etc. from INamedTypeSymbol
    ├── SchemaModel.cs                   — intermediate model (field name, type, width, …)
    ├── FlatReaderEmitter.cs             — renders C# source for OrderFlatReader
    ├── FlatWriterEmitter.cs             — renders C# source for OrderFlatWriter
    ├── FlatReaderGenerator.cs           — IIncrementalGenerator entry point (reader)
    └── FlatWriterGenerator.cs           — IIncrementalGenerator entry point (writer)

tests/
└── FlatFlow.SourceGenerators.Tests/
    ├── FlatFlow.SourceGenerators.Tests.csproj
    ├── FlatReaderGeneratorTests.cs      — snapshot + diagnostic tests
    └── FlatWriterGeneratorTests.cs
```

---

## Task 1: Marker Attributes + Generator Project Scaffold

**Files:**
- Create: `src/FlatFlow.Attributes/GenerateFlatReaderAttribute.cs`
- Create: `src/FlatFlow.Attributes/GenerateFlatWriterAttribute.cs`
- Create: `src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj`
- Add to sln: `FlatFlow.SourceGenerators`

- [ ] **Step 1: Create `GenerateFlatReaderAttribute`**

```csharp
// src/FlatFlow.Attributes/GenerateFlatReaderAttribute.cs
namespace FlatFlow.Attributes;

/// <summary>
/// Triggers source generation of a typed flat-file reader for the decorated type.
/// The type must also carry <see cref="DelimitedRecordAttribute"/> or
/// <see cref="FixedLengthRecordAttribute"/> and have fields annotated with
/// <see cref="FieldAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateFlatReaderAttribute : Attribute { }
```

- [ ] **Step 2: Create `GenerateFlatWriterAttribute`**

```csharp
// src/FlatFlow.Attributes/GenerateFlatWriterAttribute.cs
namespace FlatFlow.Attributes;

/// <summary>
/// Triggers source generation of a typed flat-file writer for the decorated type.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateFlatWriterAttribute : Attribute { }
```

- [ ] **Step 3: Create `FlatFlow.SourceGenerators.csproj`**

```xml
<!-- src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <!-- Generators must target netstandard2.0 so all Roslyn hosts can load them -->
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>
    <IsRoslynComponent>true</IsRoslynComponent>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.8.0" PrivateAssets="all" />
    <PackageReference Include="Microsoft.CodeAnalysis.Analyzers" Version="3.3.4" PrivateAssets="all" />
  </ItemGroup>

  <!-- Reference FlatFlow.Attributes sources directly (no runtime dep) -->
  <ItemGroup>
    <ProjectReference Include="..\FlatFlow.Attributes\FlatFlow.Attributes.csproj"
                      PrivateAssets="all" />
  </ItemGroup>
</Project>
```

- [ ] **Step 4: Add to solution**

```bash
dotnet sln add src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj
```

- [ ] **Step 5: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj
```

Expected: Build succeeds.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow.Attributes/GenerateFlatReaderAttribute.cs src/FlatFlow.Attributes/GenerateFlatWriterAttribute.cs src/FlatFlow.SourceGenerators/ FlatFlow.sln
git commit -m "feat: [GenerateFlatReader]/[GenerateFlatWriter] attributes + generator project scaffold (task 18)"
```

---

## Task 2: FlatReaderBase\<T\> and FlatWriterBase\<T\>

**Files:**
- Create: `src/FlatFlow/FlatReaderBase.cs`
- Create: `src/FlatFlow/FlatWriterBase.cs`
- Modify: `tests/FlatFlow.Tests/FlatReaderTests.cs` (add smoke test)

These abstract base classes provide the same public API as `FlatReader<T>` / `FlatWriter<T>` but delegate mapping to abstract methods that generated subclasses implement without reflection.

- [ ] **Step 1: Write the failing test**

```csharp
// Append to tests/FlatFlow.Tests/FlatReaderTests.cs

// A hand-written generated reader (simulates what the source generator emits)
private sealed class ManualOrderReader : FlatReaderBase<Order>
{
    public ManualOrderReader(Stream stream, DelimitedSchema schema, ReaderOptions? options = null)
        : base(stream, schema, options) { }

    protected override Order Map(RawRecord record)
    {
        return new Order
        {
            Id     = new Int32Converter().Parse(record.GetField(0)),
            Name   = new StringConverter().Parse(record.GetField(1)),
            Amount = new DecimalConverter().Parse(record.GetField(2)),
        };
    }
}

[Fact]
public void FlatReaderBase_GeneratedSubclass_Works()
{
    using var reader = new ManualOrderReader(Csv("1,Alice,9.99"), OrderSchema());
    var list = reader.Read().ToList();
    Assert.Equal(1, list.Count);
    Assert.Equal(1, list[0].Id);
    Assert.Equal("Alice", list[0].Name);
}
```

- [ ] **Step 2: Run to verify test fails**

```bash
dotnet test tests/FlatFlow.Tests --filter "FlatReaderBase_GeneratedSubclass_Works" -v m
```

Expected: compilation failure — `FlatReaderBase<T>` doesn't exist.

- [ ] **Step 3: Create `FlatReaderBase<T>`**

```csharp
// src/FlatFlow/FlatReaderBase.cs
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
```

- [ ] **Step 4: Create `FlatWriterBase<T>`**

```csharp
// src/FlatFlow/FlatWriterBase.cs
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
        foreach (var item in items)
            _raw.WriteRecord(Unmap(item));
    }

    public async Task WriteAsync(IEnumerable<T> items,
        System.Threading.CancellationToken cancellationToken = default)
    {
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _raw.WriteRecord(Unmap(item));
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

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FlatReaderBase_GeneratedSubclass_Works" -v m
```

Expected: PASS.

- [ ] **Step 6: Run full test suite**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/FlatReaderBase.cs src/FlatFlow/FlatWriterBase.cs tests/FlatFlow.Tests/FlatReaderTests.cs
git commit -m "feat: FlatReaderBase<T> + FlatWriterBase<T> — abstract base for generated readers/writers (task 19)"
```

---

## Task 3: SchemaModel + SchemaExtractor

**Files:**
- Create: `src/FlatFlow.SourceGenerators/SchemaModel.cs`
- Create: `src/FlatFlow.SourceGenerators/SchemaExtractor.cs`

These are compile-time equivalents of `AttributeSchemaBuilder`. They operate on Roslyn `INamedTypeSymbol` (not runtime `Type`) and produce an intermediate `SchemaModel` that the emitters consume.

- [ ] **Step 1: Create `SchemaModel`**

```csharp
// src/FlatFlow.SourceGenerators/SchemaModel.cs
namespace FlatFlow.SourceGenerators;

internal enum SchemaKind { Delimited, FixedLength }
internal enum FieldAlignment { Left, Right }

internal sealed record SchemaModel(
    SchemaKind Kind,
    string Namespace,
    string TypeName,
    char Delimiter,
    char QuoteChar,
    bool HasHeader,
    bool TrimWhitespace,
    string? CommentPrefix,
    IReadOnlyList<FieldModel> Fields);

internal sealed record FieldModel(
    int Index,           // 1-based [Field(index)]
    string PropertyName,
    string PropertyTypeName,    // e.g. "int", "string", "decimal"
    string FullPropertyTypeName, // e.g. "System.Int32"
    bool IsNullable,
    int Width,           // fixed-length only
    FieldAlignment Alignment,
    char Padding,
    string? ConverterTypeName); // null = use ConverterRegistry
```

- [ ] **Step 2: Create `SchemaExtractor`**

```csharp
// src/FlatFlow.SourceGenerators/SchemaExtractor.cs
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlatFlow.SourceGenerators;

internal static class SchemaExtractor
{
    private const string DelimitedRecordAttr    = "FlatFlow.Attributes.DelimitedRecordAttribute";
    private const string FixedLengthRecordAttr  = "FlatFlow.Attributes.FixedLengthRecordAttribute";
    private const string HasHeaderAttr          = "FlatFlow.Attributes.HasHeaderAttribute";
    private const string FieldAttr              = "FlatFlow.Attributes.FieldAttribute";
    private const string FieldConverterAttr     = "FlatFlow.Attributes.FieldConverterAttribute";
    private const string FieldIgnoredAttr       = "FlatFlow.Attributes.FieldIgnoredAttribute";

    /// <summary>
    /// Tries to extract a <see cref="SchemaModel"/> from the given type symbol.
    /// Returns null and emits a diagnostic if the type is invalid.
    /// </summary>
    internal static SchemaModel? TryExtract(
        INamedTypeSymbol typeSymbol,
        SourceProductionContext ctx)
    {
        var delimitedAttr    = GetAttribute(typeSymbol, DelimitedRecordAttr);
        var fixedLengthAttr  = GetAttribute(typeSymbol, FixedLengthRecordAttr);

        if (delimitedAttr is null && fixedLengthAttr is null)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.MissingRecordAttribute,
                typeSymbol.Locations.FirstOrDefault(),
                typeSymbol.Name));
            return null;
        }

        var kind = delimitedAttr is not null ? SchemaKind.Delimited : SchemaKind.FixedLength;
        char delimiter = kind == SchemaKind.Delimited
            ? (char)(delimitedAttr!.ConstructorArguments.FirstOrDefault().Value ?? ',')
            : '\0';
        char quoteChar = kind == SchemaKind.Delimited
            ? GetNamedChar(delimitedAttr!, "QuoteChar", '"')
            : '\0';
        bool hasHeader    = GetAttribute(typeSymbol, HasHeaderAttr) is not null;
        bool trimWs       = kind == SchemaKind.Delimited && GetNamedBool(delimitedAttr!, "TrimWhitespace", true);
        string? commentPfx = kind == SchemaKind.Delimited
            ? GetNamedString(delimitedAttr!, "CommentPrefix")
            : null;

        var fields = new List<FieldModel>();
        foreach (var member in typeSymbol.GetMembers().OfType<IPropertySymbol>())
        {
            if (GetAttribute(member, FieldIgnoredAttr) is not null) continue;
            var fieldAttr = GetAttribute(member, FieldAttr);
            if (fieldAttr is null) continue;

            int index   = (int)(fieldAttr.ConstructorArguments[0].Value ?? 0);
            int width   = (int)(GetNamedValue(fieldAttr, "Width") ?? 0);
            var alignRaw = GetNamedValue(fieldAttr, "Align");
            var align   = alignRaw is int a && a == 1 ? FieldAlignment.Right : FieldAlignment.Left;
            char pad    = (char)(GetNamedValue(fieldAttr, "Padding") ?? ' ');

            var convAttr = GetAttribute(member, FieldConverterAttr);
            string? converterType = convAttr is not null
                ? ((INamedTypeSymbol?)convAttr.ConstructorArguments[0].Value)?.ToDisplayString()
                : null;

            bool nullable = member.Type.NullableAnnotation == NullableAnnotation.Annotated;

            fields.Add(new FieldModel(
                Index: index,
                PropertyName: member.Name,
                PropertyTypeName: member.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                FullPropertyTypeName: member.Type.ToDisplayString(),
                IsNullable: nullable,
                Width: width,
                Alignment: align,
                Padding: pad,
                ConverterTypeName: converterType));
        }

        if (fields.Count == 0)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.NoFieldsDefined,
                typeSymbol.Locations.FirstOrDefault(),
                typeSymbol.Name));
            return null;
        }

        var ns = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString();

        return new SchemaModel(
            Kind: kind,
            Namespace: ns,
            TypeName: typeSymbol.Name,
            Delimiter: delimiter,
            QuoteChar: quoteChar,
            HasHeader: hasHeader,
            TrimWhitespace: trimWs,
            CommentPrefix: commentPfx,
            Fields: fields.OrderBy(f => f.Index).ToList());
    }

    private static AttributeData? GetAttribute(ISymbol symbol, string fullName) =>
        symbol.GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == fullName);

    private static char GetNamedChar(AttributeData attr, string name, char @default)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value is char c ? c : @default;
    }

    private static bool GetNamedBool(AttributeData attr, string name, bool @default)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value is bool b ? b : @default;
    }

    private static string? GetNamedString(AttributeData attr, string name)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value as string;
    }

    private static object? GetNamedValue(AttributeData attr, string name)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value;
    }
}
```

- [ ] **Step 3: Create `Diagnostics`**

```csharp
// src/FlatFlow.SourceGenerators/Diagnostics.cs
using Microsoft.CodeAnalysis;

namespace FlatFlow.SourceGenerators;

internal static class Diagnostics
{
    public static readonly DiagnosticDescriptor MissingRecordAttribute = new(
        id:             "FF0001",
        title:          "Missing record attribute",
        messageFormat:  "Type '{0}' has neither [DelimitedRecord] nor [FixedLengthRecord].",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoFieldsDefined = new(
        id:             "FF0002",
        title:          "No fields defined",
        messageFormat:  "Type '{0}' has no properties annotated with [Field].",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FixedLengthZeroWidth = new(
        id:             "FF0003",
        title:          "Field width is zero",
        messageFormat:  "Property '{0}.{1}' has [Field(Width=0)]. Fixed-length fields require Width > 0.",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OnErrorWithReadResults = new(
        id:             "FF0004",
        title:          "OnError with ReadResults",
        messageFormat:  "Setting ReaderOptions.OnError and calling ReadResults() is a conflict. Remove OnError.",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
```

- [ ] **Step 4: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj
```

Expected: Build succeeds.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow.SourceGenerators/SchemaModel.cs src/FlatFlow.SourceGenerators/SchemaExtractor.cs src/FlatFlow.SourceGenerators/Diagnostics.cs
git commit -m "feat: SchemaExtractor + SchemaModel + Diagnostics — Roslyn schema extraction (task 20)"
```

---

## Task 4: FlatReaderEmitter + FlatWriterEmitter

**Files:**
- Create: `src/FlatFlow.SourceGenerators/FlatReaderEmitter.cs`
- Create: `src/FlatFlow.SourceGenerators/FlatWriterEmitter.cs`

These render the C# source text for `OrderFlatReader : FlatReaderBase<Order>` and `OrderFlatWriter : FlatWriterBase<Order>`.

- [ ] **Step 1: Create `FlatReaderEmitter`**

```csharp
// src/FlatFlow.SourceGenerators/FlatReaderEmitter.cs
using System.Text;

namespace FlatFlow.SourceGenerators;

internal static class FlatReaderEmitter
{
    internal static string Emit(SchemaModel schema)
    {
        var sb = new StringBuilder();
        string ns       = schema.Namespace;
        string typeName = schema.TypeName;
        string readerName = $"{typeName}FlatReader";

        // Schema construction expression
        string schemaExpr = BuildSchemaExpression(schema);

        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using FlatFlow;");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(ns))
        {
            sb.AppendLine($"namespace {ns};");
            sb.AppendLine();
        }

        sb.AppendLine($"/// <summary>Source-generated flat-file reader for <see cref=\"{typeName}\"/>.</summary>");
        sb.AppendLine($"public sealed partial class {readerName} : global::FlatFlow.FlatReaderBase<{typeName}>");
        sb.AppendLine("{");
        sb.AppendLine($"    private static readonly global::FlatFlow.{SchemaTypeName(schema)} _schema = {schemaExpr};");
        sb.AppendLine();
        sb.AppendLine($"    public {readerName}(global::System.IO.Stream stream,");
        sb.AppendLine($"        global::FlatFlow.ReaderOptions? options = null)");
        sb.AppendLine($"        : base(stream, _schema, options) {{ }}");
        sb.AppendLine();
        sb.AppendLine($"    protected override {typeName} Map(global::FlatFlow.RawRecord record)");
        sb.AppendLine("    {");
        sb.AppendLine($"        var obj = new {typeName}();");

        int schemaIndex = 0;
        foreach (var field in schema.Fields)
        {
            string converter = field.ConverterTypeName is not null
                ? $"new {field.ConverterTypeName}()"
                : $"global::FlatFlow.ConverterRegistry.Get<{field.FullPropertyTypeName}>()";
            sb.AppendLine($"        obj.{field.PropertyName} = {converter}.Parse(record.GetField({schemaIndex}));");
            schemaIndex++;
        }

        sb.AppendLine($"        return obj;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string SchemaTypeName(SchemaModel schema) =>
        schema.Kind == SchemaKind.Delimited ? "DelimitedSchema" : "FixedLengthSchema";

    private static string BuildSchemaExpression(SchemaModel schema)
    {
        if (schema.Kind == SchemaKind.Delimited)
            return BuildDelimitedExpression(schema);
        return BuildFixedLengthExpression(schema);
    }

    private static string BuildDelimitedExpression(SchemaModel schema)
    {
        var sb = new StringBuilder();
        sb.Append($"global::FlatFlow.DelimitedSchema.Define(o => o");
        sb.Append($".Delimiter('{schema.Delimiter}')");
        if (schema.QuoteChar != '"') sb.Append($".Quote('{schema.QuoteChar}')");
        if (schema.HasHeader) sb.Append(".HasHeader()");
        if (!schema.TrimWhitespace) sb.Append(".NoTrimming()");
        if (schema.CommentPrefix is not null) sb.Append($".Comment(\"{schema.CommentPrefix}\")");
        sb.Append(")");
        foreach (var f in schema.Fields)
            sb.Append($"\n        .AddField<{f.FullPropertyTypeName}>(\"{f.PropertyName}\")");
        sb.Append("\n        .Build()");
        return sb.ToString();
    }

    private static string BuildFixedLengthExpression(SchemaModel schema)
    {
        var sb = new StringBuilder();
        sb.Append("global::FlatFlow.FixedLengthSchema.Define()");
        foreach (var f in schema.Fields)
        {
            string align = f.Alignment == FieldAlignment.Right ? ".AlignRight()" : ".AlignLeft()";
            sb.Append($"\n        .AddField<{f.FullPropertyTypeName}>(\"{f.PropertyName}\", " +
                      $"f => f.Width({f.Width}){align}.Pad('{f.Padding}'))");
        }
        sb.Append("\n        .Build()");
        return sb.ToString();
    }
}
```

- [ ] **Step 2: Create `FlatWriterEmitter`**

```csharp
// src/FlatFlow.SourceGenerators/FlatWriterEmitter.cs
using System.Text;

namespace FlatFlow.SourceGenerators;

internal static class FlatWriterEmitter
{
    internal static string Emit(SchemaModel schema)
    {
        var sb = new StringBuilder();
        string ns        = schema.Namespace;
        string typeName  = schema.TypeName;
        string writerName = $"{typeName}FlatWriter";

        string schemaTypeName = schema.Kind == SchemaKind.Delimited
            ? "DelimitedSchema" : "FixedLengthSchema";
        string schemaExpr = schema.Kind == SchemaKind.Delimited
            ? FlatReaderEmitter.BuildDelimitedExpressionInternal(schema)
            : FlatReaderEmitter.BuildFixedLengthExpressionInternal(schema);

        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using FlatFlow;");
        sb.AppendLine();
        if (!string.IsNullOrEmpty(ns)) { sb.AppendLine($"namespace {ns};"); sb.AppendLine(); }

        sb.AppendLine($"public sealed partial class {writerName} : global::FlatFlow.FlatWriterBase<{typeName}>");
        sb.AppendLine("{");
        sb.AppendLine($"    private static readonly global::FlatFlow.{schemaTypeName} _schema = {schemaExpr};");
        sb.AppendLine();
        sb.AppendLine($"    public {writerName}(global::System.IO.Stream stream,");
        sb.AppendLine($"        global::FlatFlow.WriterOptions? options = null)");
        sb.AppendLine($"        : base(stream, _schema, options) {{ }}");
        sb.AppendLine();
        sb.AppendLine($"    protected override string[] Unmap({typeName} instance)");
        sb.AppendLine("    {");
        sb.AppendLine($"        return new string[{schema.Fields.Count}]");
        sb.AppendLine("        {");
        foreach (var f in schema.Fields)
        {
            string converter = f.ConverterTypeName is not null
                ? $"new {f.ConverterTypeName}()"
                : $"global::FlatFlow.ConverterRegistry.Get<{f.FullPropertyTypeName}>()";
            sb.AppendLine($"            FormatField({converter}, instance.{f.PropertyName}),");
        }
        sb.AppendLine("        };");
        sb.AppendLine("    }");
        sb.AppendLine();
        // Helper: FormatField avoids string allocation via span
        sb.AppendLine("    private static string FormatField<T>(global::FlatFlow.ITypeConverter<T> conv, T value)");
        sb.AppendLine("    {");
        sb.AppendLine("        global::System.Span<char> buf = stackalloc char[conv.MaxFormattedLength];");
        sb.AppendLine("        int written = conv.Format(value, buf);");
        sb.AppendLine("        return new string(buf[..written]);");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
```

> The `FlatWriterEmitter` calls `FlatReaderEmitter.BuildDelimitedExpressionInternal(...)` — make `BuildDelimitedExpression` and `BuildFixedLengthExpression` in `FlatReaderEmitter` `internal static` (rename from private). Update `FlatReaderEmitter` accordingly:

```csharp
// Change in FlatReaderEmitter.cs:
internal static string BuildDelimitedExpressionInternal(SchemaModel schema) =>
    BuildDelimitedExpression(schema);

internal static string BuildFixedLengthExpressionInternal(SchemaModel schema) =>
    BuildFixedLengthExpression(schema);
```

- [ ] **Step 3: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj
```

Expected: Build succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/FlatFlow.SourceGenerators/FlatReaderEmitter.cs src/FlatFlow.SourceGenerators/FlatWriterEmitter.cs
git commit -m "feat: FlatReaderEmitter + FlatWriterEmitter — code generation for typed readers/writers (task 21)"
```

---

## Task 5: Incremental Generator Wiring

**Files:**
- Create: `src/FlatFlow.SourceGenerators/FlatReaderGenerator.cs`
- Create: `src/FlatFlow.SourceGenerators/FlatWriterGenerator.cs`

- [ ] **Step 1: Create `FlatReaderGenerator`**

```csharp
// src/FlatFlow.SourceGenerators/FlatReaderGenerator.cs
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlatFlow.SourceGenerators;

[Generator]
public sealed class FlatReaderGenerator : IIncrementalGenerator
{
    private const string GenerateFlatReaderAttr = "FlatFlow.Attributes.GenerateFlatReaderAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenerateFlatReaderAttr,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol)
            .Where(static sym => sym is not null);

        context.RegisterSourceOutput(candidates, static (ctx, typeSymbol) =>
        {
            var schema = SchemaExtractor.TryExtract(typeSymbol, ctx);
            if (schema is null) return;

            string source = FlatReaderEmitter.Emit(schema);
            ctx.AddSource($"{typeSymbol.Name}FlatReader.g.cs", source);
        });
    }
}
```

- [ ] **Step 2: Create `FlatWriterGenerator`**

```csharp
// src/FlatFlow.SourceGenerators/FlatWriterGenerator.cs
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlatFlow.SourceGenerators;

[Generator]
public sealed class FlatWriterGenerator : IIncrementalGenerator
{
    private const string GenerateFlatWriterAttr = "FlatFlow.Attributes.GenerateFlatWriterAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenerateFlatWriterAttr,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol)
            .Where(static sym => sym is not null);

        context.RegisterSourceOutput(candidates, static (ctx, typeSymbol) =>
        {
            var schema = SchemaExtractor.TryExtract(typeSymbol, ctx);
            if (schema is null) return;

            string source = FlatWriterEmitter.Emit(schema);
            ctx.AddSource($"{typeSymbol.Name}FlatWriter.g.cs", source);
        });
    }
}
```

- [ ] **Step 3: Build to confirm no errors**

```bash
dotnet build src/FlatFlow.SourceGenerators/FlatFlow.SourceGenerators.csproj
```

Expected: Build succeeds.

- [ ] **Step 4: Commit**

```bash
git add src/FlatFlow.SourceGenerators/FlatReaderGenerator.cs src/FlatFlow.SourceGenerators/FlatWriterGenerator.cs
git commit -m "feat: FlatReaderGenerator + FlatWriterGenerator — incremental generator wiring (task 22)"
```

---

## Task 6: Test Project + Snapshot Tests

**Files:**
- Create: `tests/FlatFlow.SourceGenerators.Tests/FlatFlow.SourceGenerators.Tests.csproj`
- Create: `tests/FlatFlow.SourceGenerators.Tests/FlatReaderGeneratorTests.cs`
- Create: `tests/FlatFlow.SourceGenerators.Tests/FlatWriterGeneratorTests.cs`

- [ ] **Step 1: Create test project**

```bash
dotnet new xunit -n FlatFlow.SourceGenerators.Tests -o tests/FlatFlow.SourceGenerators.Tests -f net8.0
dotnet sln add tests/FlatFlow.SourceGenerators.Tests/FlatFlow.SourceGenerators.Tests.csproj
```

- [ ] **Step 2: Edit `FlatFlow.SourceGenerators.Tests.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.9.0" />
    <PackageReference Include="xunit" Version="2.7.0" />
    <PackageReference Include="xunit.runner.visualstudio" Version="2.5.7" PrivateAssets="all" />
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.8.0" />
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp.SourceGenerators.Testing.XUnit" Version="1.1.2" />
    <PackageReference Include="Verify.SourceGenerators" Version="2.4.0" />
    <PackageReference Include="Verify.Xunit" Version="23.5.2" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\FlatFlow.SourceGenerators\FlatFlow.SourceGenerators.csproj" />
    <ProjectReference Include="..\..\src\FlatFlow.Attributes\FlatFlow.Attributes.csproj" />
    <ProjectReference Include="..\..\src\FlatFlow\FlatFlow.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 3: Write generator tests**

```csharp
// tests/FlatFlow.SourceGenerators.Tests/FlatReaderGeneratorTests.cs
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace FlatFlow.SourceGenerators.Tests;

public class FlatReaderGeneratorTests
{
    private static Compilation CreateCompilation(string source)
    {
        var refs = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .ToList();

        refs.Add(MetadataReference.CreateFromFile(typeof(FlatFlow.Attributes.DelimitedRecordAttribute).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(FlatFlow.FlatReader<>).Assembly.Location));

        return CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: new[] { CSharpSyntaxTree.ParseText(source) },
            references: refs,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    [Fact]
    public void Generator_EmitsReaderForDelimitedType()
    {
        var source = """
            using FlatFlow.Attributes;
            [DelimitedRecord(',')]
            [GenerateFlatReader]
            public partial class Order
            {
                [Field(1)] public int Id { get; set; }
                [Field(2)] public string Name { get; set; } = "";
            }
            """;

        var compilation = CreateCompilation(source);
        var generator = new FlatReaderGenerator();
        var driver = CSharpGeneratorDriver.Create(generator)
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Empty(results.Diagnostics);
        Assert.Equal(1, results.GeneratedTrees.Length);

        var generatedSource = results.GeneratedTrees[0].ToString();
        Assert.Contains("class OrderFlatReader", generatedSource);
        Assert.Contains(": global::FlatFlow.FlatReaderBase<Order>", generatedSource);
        Assert.Contains("obj.Id =", generatedSource);
        Assert.Contains("obj.Name =", generatedSource);
    }

    [Fact]
    public void Generator_EmitsDiagnosticForMissingRecordAttribute()
    {
        var source = """
            using FlatFlow.Attributes;
            [GenerateFlatReader]
            public partial class Bare
            {
                [Field(1)] public int Id { get; set; }
            }
            """;

        var compilation = CreateCompilation(source);
        var generator = new FlatReaderGenerator();
        var driver = CSharpGeneratorDriver.Create(generator)
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Single(results.Diagnostics, d => d.Id == "FF0001");
        Assert.Empty(results.GeneratedTrees);
    }
}
```

- [ ] **Step 4: Run generator tests**

```bash
dotnet test tests/FlatFlow.SourceGenerators.Tests -v m
```

Expected: PASS — 2 tests.

- [ ] **Step 5: Run full test suite**

```bash
dotnet test -v m
```

Expected: All tests pass across all projects.

- [ ] **Step 6: Commit**

```bash
git add tests/FlatFlow.SourceGenerators.Tests/
git commit -m "test: source generator snapshot + diagnostic tests (task 23)"
```
