# FlatFlow — Plan 5: Hierarchical Reader/Writer

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build `FileLayout`, `HierarchicalFlatReader`, and `HierarchicalFlatWriter` — the highest-level API for files with multiple record types arranged in a defined sequence (file/batch headers, detail records, trailers), with cardinality enforcement, sequence validation, and both aggregated and streaming read modes.

**Architecture:** `FileLayout` is a fluent builder that produces an immutable `FileLayoutDefinition` — a tree of `ILayoutNode` (either `RecordLayoutNode<T>` or `GroupLayoutNode`). Each record node carries a `ReadOnlySpan<char> → bool` identification predicate and a `Schema` (derived from attributes via `AttributeSchemaBuilder`). `HierarchicalFlatReader` reads line-by-line, identifies each line's type via predicates, maps it using the corresponding reflection mapper, enforces cardinality and sequence rules, and collects or throws errors per `LayoutOptions`. The aggregated `Read()` returns a `FileResult`; streaming `ReadFlattened()` yields `FlatEntry<T>` values. `HierarchicalFlatWriter` writes records in sequence via a callback API. **Depends on Plan 3** (attributes + `AttributeSchemaBuilder`).

**Tech Stack:** C# 12, netstandard2.1 / net8.0, xUnit 2.

---

## File Map

```
src/FlatFlow/
└── Hierarchical/
    ├── Cardinality.cs               — struct: IsRequired + AllowMany
    ├── ILayoutNode.cs               — discriminated union marker interface
    ├── RecordLayoutNode.cs          — record node: type, schema, identifier predicate, cardinality
    ├── GroupLayoutNode.cs           — group node: children + cardinality
    ├── FileLayoutDefinition.cs      — immutable list of top-level ILayoutNode
    ├── FileLayout.cs                — fluent builder → FileLayoutDefinition
    ├── FlatEntry.cs                 — FlatEntry<T> : FlatEntry for streaming output
    ├── FileResult.cs                — aggregated result: header/groups/trailer/errors
    ├── GroupResult.cs               — per-group result: header/records/trailer/errors
    ├── LayoutOptions.cs             — per-category error handler delegates + AuditMode
    └── Hierarchical/
        ├── HierarchicalFlatReader.cs
        └── HierarchicalFlatWriter.cs

tests/FlatFlow.Tests/
└── Hierarchical/
    ├── FileLayoutTests.cs
    ├── HierarchicalFlatReaderTests.cs
    └── HierarchicalFlatWriterTests.cs
```

---

## Task 1: Cardinality + Layout Node Model

**Files:**
- Create: `src/FlatFlow/Hierarchical/Cardinality.cs`
- Create: `src/FlatFlow/Hierarchical/ILayoutNode.cs`
- Create: `src/FlatFlow/Hierarchical/RecordLayoutNode.cs`
- Create: `src/FlatFlow/Hierarchical/GroupLayoutNode.cs`
- Create: `src/FlatFlow/Hierarchical/FileLayoutDefinition.cs`
- Create: `tests/FlatFlow.Tests/Hierarchical/FileLayoutTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Hierarchical/FileLayoutTests.cs
using FlatFlow.Attributes;

namespace FlatFlow.Tests.Hierarchical;

public class FileLayoutTests
{
    [DelimitedRecord(',')]
    private sealed class Header  { [Field(1)] public string Tag { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class Detail  { [Field(1)] public int Amount { get; set; } }

    [DelimitedRecord(',')]
    private sealed class Trailer { [Field(1)] public string Tag { get; set; } = ""; }

    [Fact]
    public void FileLayoutDefinition_HasExpectedNodes()
    {
        var layout = FileLayout.Define()
            .Record<Header>(r => r.Optional().IdentifiedBy(line => line[0] == 'H'))
            .Record<Detail>(r => r.Required().Many().IdentifiedBy(line => line[0] == 'D'))
            .Record<Trailer>(r => r.Optional().IdentifiedBy(line => line[0] == 'T'))
            .Build();

        Assert.Equal(3, layout.Nodes.Count);
        Assert.IsType<RecordLayoutNode<Header>>(layout.Nodes[0]);
        Assert.IsType<RecordLayoutNode<Detail>>(layout.Nodes[1]);
        Assert.IsType<RecordLayoutNode<Trailer>>(layout.Nodes[2]);
    }

    [Fact]
    public void RecordLayoutNode_Cardinality_Required_Many()
    {
        var layout = FileLayout.Define()
            .Record<Detail>(r => r.Required().Many().IdentifiedBy(line => line[0] == 'D'))
            .Build();

        var node = (RecordLayoutNode<Detail>)layout.Nodes[0];
        Assert.True(node.Cardinality.IsRequired);
        Assert.True(node.Cardinality.AllowMany);
    }

    [Fact]
    public void IdentificationPredicate_MatchesCorrectLine()
    {
        var layout = FileLayout.Define()
            .Record<Header>(r => r.Optional().IdentifiedBy(line => line[0] == 'H'))
            .Build();

        var node = (RecordLayoutNode<Header>)layout.Nodes[0];
        Assert.True(node.Identify("HEADER".AsSpan()));
        Assert.False(node.Identify("DETAIL".AsSpan()));
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FileLayoutTests" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Create `Cardinality`**

```csharp
// src/FlatFlow/Hierarchical/Cardinality.cs
namespace FlatFlow.Hierarchical;

internal readonly struct Cardinality
{
    public bool IsRequired { get; init; }
    public bool AllowMany  { get; init; }

    public static readonly Cardinality OptionalSingle  = new() { IsRequired = false, AllowMany = false };
    public static readonly Cardinality RequiredSingle  = new() { IsRequired = true,  AllowMany = false };
    public static readonly Cardinality OptionalMany    = new() { IsRequired = false, AllowMany = true  };
    public static readonly Cardinality RequiredMany    = new() { IsRequired = true,  AllowMany = true  };
}
```

- [ ] **Step 4: Create `ILayoutNode`**

```csharp
// src/FlatFlow/Hierarchical/ILayoutNode.cs
namespace FlatFlow.Hierarchical;

/// <summary>Marker interface for nodes in a <see cref="FileLayoutDefinition"/>.</summary>
public interface ILayoutNode
{
    Cardinality Cardinality { get; }
}
```

- [ ] **Step 5: Create `RecordLayoutNode<T>`**

```csharp
// src/FlatFlow/Hierarchical/RecordLayoutNode.cs
using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

/// <summary>
/// Describes one record type within a <see cref="FileLayoutDefinition"/>.
/// </summary>
public sealed class RecordLayoutNode<T> : ILayoutNode where T : new()
{
    private readonly Func<ReadOnlySpan<char>, bool> _identifier;
    internal readonly object _schema;        // DelimitedSchema or FixedLengthSchema
    internal readonly CompiledMapper<T> _mapper;

    internal RecordLayoutNode(
        Cardinality cardinality,
        Func<ReadOnlySpan<char>, bool> identifier,
        object schema,
        CompiledMapper<T> mapper)
    {
        Cardinality = cardinality;
        _identifier = identifier;
        _schema     = schema;
        _mapper     = mapper;
    }

    public Cardinality Cardinality { get; }
    public Type RecordType => typeof(T);

    /// <summary>Returns true if <paramref name="line"/> belongs to this record type.</summary>
    public bool Identify(ReadOnlySpan<char> line) => _identifier(line);

    /// <summary>Parses a raw record and returns the typed instance.</summary>
    internal T Map(RawRecord record) => _mapper.Map(record);
}
```

- [ ] **Step 6: Create `GroupLayoutNode`**

```csharp
// src/FlatFlow/Hierarchical/GroupLayoutNode.cs
namespace FlatFlow.Hierarchical;

/// <summary>
/// A group is a repeating section of the file, containing an ordered set of child nodes.
/// </summary>
public sealed class GroupLayoutNode : ILayoutNode
{
    internal GroupLayoutNode(Cardinality cardinality, IReadOnlyList<ILayoutNode> children)
    {
        Cardinality = cardinality;
        Children    = children;
    }

    public Cardinality Cardinality { get; }
    public IReadOnlyList<ILayoutNode> Children { get; }
}
```

- [ ] **Step 7: Create `FileLayoutDefinition`**

```csharp
// src/FlatFlow/Hierarchical/FileLayoutDefinition.cs
namespace FlatFlow.Hierarchical;

/// <summary>Immutable description of a multi-record flat file's structure.</summary>
public sealed class FileLayoutDefinition
{
    internal FileLayoutDefinition(IReadOnlyList<ILayoutNode> nodes) => Nodes = nodes;
    public IReadOnlyList<ILayoutNode> Nodes { get; }
}
```

- [ ] **Step 8: Run to verify tests still fail (FileLayout builder missing)**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FileLayoutTests" -v m
```

Expected: compilation failure — `FileLayout` doesn't exist yet.

---

## Task 2: FileLayout Fluent Builder

**Files:**
- Create: `src/FlatFlow/Hierarchical/FileLayout.cs`

- [ ] **Step 1: Create `FileLayout` + `RecordNodeBuilder<T>` + `GroupBuilder`**

```csharp
// src/FlatFlow/Hierarchical/FileLayout.cs
using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

public static class FileLayout
{
    public static FileLayoutBuilder Define() => new();
}

public sealed class FileLayoutBuilder
{
    private readonly List<ILayoutNode> _nodes = new();

    public FileLayoutBuilder Record<T>(Action<RecordNodeBuilder<T>> configure) where T : new()
    {
        var builder = new RecordNodeBuilder<T>();
        configure(builder);
        _nodes.Add(builder.Build());
        return this;
    }

    public FileLayoutBuilder Group(Action<GroupBuilder> configure)
    {
        var builder = new GroupBuilder();
        configure(builder);
        _nodes.Add(builder.Build());
        return this;
    }

    public FileLayoutDefinition Build() => new(_nodes.AsReadOnly());
}

/// <summary>Builder for a single record type node in a <see cref="FileLayoutDefinition"/>.</summary>
public sealed class RecordNodeBuilder<T> where T : new()
{
    private bool _required;
    private bool _many;
    private Func<ReadOnlySpan<char>, bool>? _identifier;

    public RecordNodeBuilder<T> Required()  { _required = true;  return this; }
    public RecordNodeBuilder<T> Optional()  { _required = false; return this; }
    public RecordNodeBuilder<T> Many()      { _many = true;      return this; }

    public RecordNodeBuilder<T> IdentifiedBy(Func<ReadOnlySpan<char>, bool> predicate)
    {
        _identifier = predicate;
        return this;
    }

    internal RecordLayoutNode<T> Build()
    {
        if (_identifier is null)
            throw new FlatFlowException(
                $"Record type '{typeof(T).Name}' must have an identification predicate. " +
                $"Call .IdentifiedBy(line => ...) on the record node.");

        var cardinality = new Cardinality { IsRequired = _required, AllowMany = _many };

        // Derive schema from attributes — Plan 3 must already be complete
        var type = typeof(T);
        object schema;
        CompiledMapper<T> mapper;

        if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
        {
            var s = AttributeSchemaBuilder.BuildDelimited<T>();
            schema = s;
            mapper = ReflectionMapperBuilder.Build<T>(s);
        }
        else if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
        {
            var s = AttributeSchemaBuilder.BuildFixedLength<T>();
            schema = s;
            mapper = ReflectionMapperBuilder.Build<T>(s);
        }
        else
        {
            throw new FlatFlowException(
                $"Record type '{type.Name}' has neither [DelimitedRecordAttribute] nor " +
                $"[FixedLengthRecordAttribute]. Annotate the class with a record attribute.");
        }

        return new RecordLayoutNode<T>(cardinality, _identifier, schema, mapper);
    }
}

/// <summary>Builder for a group node in a <see cref="FileLayoutDefinition"/>.</summary>
public sealed class GroupBuilder
{
    private bool _required;
    private bool _many;
    private readonly List<ILayoutNode> _children = new();

    public GroupBuilder Required()  { _required = true;  return this; }
    public GroupBuilder Optional()  { _required = false; return this; }
    public GroupBuilder Many()      { _many = true;      return this; }

    public GroupBuilder Record<T>(Action<RecordNodeBuilder<T>> configure) where T : new()
    {
        var builder = new RecordNodeBuilder<T>();
        configure(builder);
        _children.Add(builder.Build());
        return this;
    }

    internal GroupLayoutNode Build()
    {
        var cardinality = new Cardinality { IsRequired = _required, AllowMany = _many };
        return new GroupLayoutNode(cardinality, _children.AsReadOnly());
    }
}
```

> `type.GetCustomAttribute<>` requires `using System.Reflection;` at top of the file. Add it.

- [ ] **Step 2: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~FileLayoutTests" -v m
```

Expected: PASS — 3 tests.

- [ ] **Step 3: Commit**

```bash
git add src/FlatFlow/Hierarchical/ tests/FlatFlow.Tests/Hierarchical/FileLayoutTests.cs
git commit -m "feat: FileLayout fluent builder + layout node model (task 24)"
```

---

## Task 3: FlatEntry\<T\>, FileResult, GroupResult, LayoutOptions

**Files:**
- Create: `src/FlatFlow/Hierarchical/FlatEntry.cs`
- Create: `src/FlatFlow/Hierarchical/FileResult.cs`
- Create: `src/FlatFlow/Hierarchical/GroupResult.cs`
- Create: `src/FlatFlow/Hierarchical/LayoutOptions.cs`

- [ ] **Step 1: Create `FlatEntry<T>`**

```csharp
// src/FlatFlow/Hierarchical/FlatEntry.cs
namespace FlatFlow.Hierarchical;

/// <summary>Base class for tagged record entries yielded by streaming reads.</summary>
public abstract class FlatEntry
{
    public long LineNumber { get; init; }
    public int? GroupIndex { get; init; }
}

/// <summary>A single typed record with its file position and group context.</summary>
public sealed class FlatEntry<T> : FlatEntry
{
    public required T Record { get; init; }
}
```

- [ ] **Step 2: Create `GroupResult`**

```csharp
// src/FlatFlow/Hierarchical/GroupResult.cs
namespace FlatFlow.Hierarchical;

public sealed class GroupResult
{
    private readonly Dictionary<Type, object> _singles = new();
    private readonly Dictionary<Type, object> _many    = new();

    internal GroupResult(int groupIndex)
    {
        GroupIndex = groupIndex;
        Errors     = new List<FlatFlowError>();
    }

    public int GroupIndex { get; }
    public IReadOnlyList<FlatFlowError> Errors { get; }

    /// <summary>Returns the single record of type <typeparamref name="T"/>, or null if absent.</summary>
    public T? Get<T>() where T : class =>
        _singles.TryGetValue(typeof(T), out var v) ? (T)v : null;

    /// <summary>Returns all records of type <typeparamref name="T"/> in this group.</summary>
    public IReadOnlyList<T> GetMany<T>() where T : class =>
        _many.TryGetValue(typeof(T), out var v) ? (IReadOnlyList<T>)v : Array.Empty<T>();

    internal void AddSingle<T>(T record) where T : class =>
        _singles[typeof(T)] = record;

    internal void AddMany<T>(T record) where T : class
    {
        if (!_many.TryGetValue(typeof(T), out var list))
            _many[typeof(T)] = list = new List<T>();
        ((List<T>)list).Add(record);
    }

    internal void AddError(FlatFlowError error) =>
        ((List<FlatFlowError>)Errors).Add(error);
}
```

- [ ] **Step 3: Create `FileResult`**

```csharp
// src/FlatFlow/Hierarchical/FileResult.cs
namespace FlatFlow.Hierarchical;

public sealed class FileResult
{
    private readonly Dictionary<Type, object> _singles = new();
    private readonly List<GroupResult>        _groups  = new();
    private readonly List<FlatFlowError>      _errors  = new();

    internal FileResult() { }

    public IReadOnlyList<GroupResult> Groups => _groups;

    /// <summary>All errors from all categories, ordered by line number.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    public bool HasErrors => _errors.Count > 0;

    /// <summary>Returns the single file-level record of type <typeparamref name="T"/>, or null.</summary>
    public T? Get<T>() where T : class =>
        _singles.TryGetValue(typeof(T), out var v) ? (T)v : null;

    internal void SetSingle<T>(T record) where T : class =>
        _singles[typeof(T)] = record;

    internal void AddGroup(GroupResult group) => _groups.Add(group);

    internal void AddError(FlatFlowError error) => _errors.Add(error);

    internal void FinalizeErrors()
    {
        // Merge group errors into file errors, then sort all by line number
        foreach (var g in _groups)
            foreach (var e in g.Errors)
                _errors.Add(e);
        _errors.Sort((a, b) => a.LineNumber.CompareTo(b.LineNumber));
    }
}
```

- [ ] **Step 4: Create `LayoutOptions`**

```csharp
// src/FlatFlow/Hierarchical/LayoutOptions.cs
namespace FlatFlow.Hierarchical;

public sealed class LayoutOptions
{
    /// <summary>Record-level parse / type conversion errors.</summary>
    public Func<FlatFlowError, ErrorAction>? OnRecordError { get; init; }

    /// <summary>Line matched no record type in the layout.</summary>
    public Func<FlatFlowError, ErrorAction>? OnUnknownRecord { get; init; }

    /// <summary>Record appeared outside its expected position in the sequence.</summary>
    public Func<FlatFlowError, ErrorAction>? OnSequenceViolation { get; init; }

    /// <summary>Validation error raised via a lifecycle hook or FlatFlowValidationException.</summary>
    public Func<FlatFlowError, ErrorAction>? OnValidationError { get; init; }

    /// <summary>Reads the entire file regardless of errors — all handlers set to Collect.</summary>
    public static readonly LayoutOptions AuditMode = new()
    {
        OnRecordError       = _ => ErrorAction.Collect,
        OnUnknownRecord     = _ => ErrorAction.Collect,
        OnSequenceViolation = _ => ErrorAction.Collect,
        OnValidationError   = _ => ErrorAction.Collect,
    };
}
```

- [ ] **Step 5: Build to confirm no errors**

```bash
dotnet build src/FlatFlow/FlatFlow.csproj
```

Expected: Build succeeds.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow/Hierarchical/FlatEntry.cs src/FlatFlow/Hierarchical/FileResult.cs src/FlatFlow/Hierarchical/GroupResult.cs src/FlatFlow/Hierarchical/LayoutOptions.cs
git commit -m "feat: FlatEntry<T>, FileResult, GroupResult, LayoutOptions (task 25)"
```

---

## Task 4: HierarchicalFlatReader — Aggregated Read()

**Files:**
- Create: `src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs`
- Create: `tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs`

This task implements the core reading loop: identify each line, map it, assemble into FileResult. Sequence validation and cardinality enforcement come in Task 5.

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs
using System.Text;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

namespace FlatFlow.Tests.Hierarchical;

public class HierarchicalFlatReaderTests
{
    private static Stream Lines(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    [DelimitedRecord(',')]
    private sealed class FileHeader  { [Field(1)] public string Code { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class BatchHeader { [Field(1)] public string Code { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class Detail      { [Field(1)] public int Amount { get; set; } }

    [DelimitedRecord(',')]
    private sealed class FileTrailer { [Field(1)] public string Code { get; set; } = ""; }

    private static FileLayoutDefinition SimpleLayout() =>
        FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Record<Detail>(r => r
                .Required().Many()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'D'))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

    [Fact]
    public void Read_SimpleFlatFile_HeaderDetailsTrailer()
    {
        var content = "H,header\nD,10\nD,20\nT,trailer\n";
        using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout());
        var result = reader.Read();

        Assert.False(result.HasErrors);
        Assert.Equal("header", result.Get<FileHeader>()!.Code);
        Assert.Equal("trailer", result.Get<FileTrailer>()!.Code);
        // Details are file-level (no groups in this layout), accessed via Groups[0] workaround,
        // but since they are at the top level with no group wrapper, they are captured differently.
        // See note below.
    }

    [Fact]
    public void Read_WithGroups_AssemblesGroupResults()
    {
        var layout = FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Group(g => g
                .Optional().Many()
                .Record<BatchHeader>(r => r
                    .Optional()
                    .IdentifiedBy(line => line.Length > 0 && line[0] == 'B'))
                .Record<Detail>(r => r
                    .Required().Many()
                    .IdentifiedBy(line => line.Length > 0 && line[0] == 'D')))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

        var content = "H,header\nB,batch1\nD,10\nD,20\nB,batch2\nD,30\nT,trailer\n";
        using var reader = new HierarchicalFlatReader(Lines(content), layout);
        var result = reader.Read();

        Assert.False(result.HasErrors);
        Assert.Equal("header", result.Get<FileHeader>()!.Code);
        Assert.Equal(2, result.Groups.Count);
        Assert.Equal("batch1", result.Groups[0].Get<BatchHeader>()!.Code);
        Assert.Equal(2, result.Groups[0].GetMany<Detail>().Count);
        Assert.Equal(1, result.Groups[1].GetMany<Detail>().Count);
        Assert.Equal("trailer", result.Get<FileTrailer>()!.Code);
    }

    [Fact]
    public void Read_AuditMode_CollectsUnknownRecordError()
    {
        var content = "H,header\nX,unknown\nD,10\n";
        using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout(), LayoutOptions.AuditMode);
        var result = reader.Read();

        Assert.True(result.HasErrors);
        Assert.Single(result.Errors, e => e.Category == ErrorCategory.UnknownRecord);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatReaderTests" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Create `HierarchicalFlatReader`**

```csharp
// src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs
using System.Text;

namespace FlatFlow.Hierarchical;

/// <summary>
/// Reads multi-record-type flat files described by a <see cref="FileLayoutDefinition"/>.
/// Not thread-safe — create one instance per read operation.
/// </summary>
public sealed class HierarchicalFlatReader : IDisposable
{
    private readonly StreamReader _reader;
    private readonly FileLayoutDefinition _layout;
    private readonly LayoutOptions _opts;
    private bool _disposed;

    public HierarchicalFlatReader(Stream stream, FileLayoutDefinition layout,
        LayoutOptions? options = null)
    {
        _layout = layout;
        _opts   = options ?? new LayoutOptions();
        _reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true,
            bufferSize: 4096, leaveOpen: false);
    }

    /// <summary>Reads the entire file and returns an assembled <see cref="FileResult"/>.</summary>
    public FileResult Read()
    {
        var result     = new FileResult();
        var flatNodes  = FlattenTopLevel(_layout.Nodes);
        long lineNumber = 0;

        GroupResult? currentGroup  = null;
        GroupLayoutNode? groupNode = null;
        int groupIndex             = 0;

        string? line;
        while ((line = _reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (line.Length == 0) continue;

            var span = line.AsSpan();

            // Try to identify this line
            bool matched = false;

            // Check top-level record nodes first (file header/trailer)
            foreach (var node in _layout.Nodes)
            {
                if (node is not ILayoutNode) continue;

                if (TryMatchRecordNode(node, span, line, lineNumber, result, currentGroup,
                        out var added) && added)
                {
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                HandleUnknownRecord(line, lineNumber, result, currentGroup);
            }
        }

        result.FinalizeErrors();
        return result;
    }

    // Attempts to match a line against all record nodes (top-level or within active group).
    // Returns true if a match was found; 'added' indicates the record was added to results.
    private bool TryMatchRecordNode(
        ILayoutNode node,
        ReadOnlySpan<char> span,
        string rawLine,
        long lineNumber,
        FileResult result,
        GroupResult? currentGroup,
        out bool added)
    {
        added = false;
        return false; // full implementation below
    }

    private void HandleUnknownRecord(string rawLine, long lineNumber,
        FileResult result, GroupResult? currentGroup)
    {
        var error = new FlatFlowError(
            lineNumber: lineNumber,
            category:   ErrorCategory.UnknownRecord,
            message:    $"Line {lineNumber} matched no record type in the layout.",
            rawLine:    rawLine);

        var action = _opts.OnUnknownRecord?.Invoke(error) ?? ErrorAction.Throw;
        if (action == ErrorAction.Throw) throw new FlatFlowException(error);
        if (action == ErrorAction.Collect)
        {
            result.AddError(error);
            currentGroup?.AddError(error);
        }
    }

    // --- Full identification + assembly logic ---

    /// <summary>
    /// Main read loop — identify each line, route to the correct node, assemble result.
    /// </summary>
    private FileResult ReadFull()
    {
        var result     = new FileResult();
        long lineNum   = 0;

        // Build a flat list of all leaf record nodes from top-level + groups
        // so we can search them in order for identification.
        var allNodes = CollectAllRecordNodes(_layout.Nodes);

        GroupResult? currentGroup = null;
        GroupLayoutNode? activeGroupNode = null;
        int groupIndex = -1;

        string? line;
        while ((line = _reader.ReadLine()) is not null)
        {
            lineNum++;
            if (line.Length == 0) continue;
            var span = line.AsSpan();

            bool identified = false;
            foreach (var (rn, isInGroup) in allNodes)
            {
                if (!rn.Identify(span)) continue;
                identified = true;

                // If this is a group-level record and we need a new group, start one
                if (isInGroup)
                {
                    // Start a new group when we hit the first record of a new group cycle
                    if (currentGroup is null ||
                        (activeGroupNode is not null && IsGroupBoundary(rn, activeGroupNode, currentGroup)))
                    {
                        if (currentGroup is not null)
                            result.AddGroup(currentGroup);
                        groupIndex++;
                        currentGroup = new GroupResult(groupIndex);
                    }

                    object? mapped = TryMapNode(rn, line, lineNum, currentGroup);
                    if (mapped is not null)
                        DispatchToGroupResult(rn, mapped, currentGroup);
                }
                else
                {
                    // Top-level file record — close any open group first
                    if (currentGroup is not null)
                    {
                        result.AddGroup(currentGroup);
                        currentGroup = null;
                    }

                    object? mapped = TryMapNode(rn, line, lineNum, null);
                    if (mapped is not null)
                        DispatchToFileResult(rn, mapped, result);
                }
                break;
            }

            if (!identified)
                HandleUnknownRecord(line, lineNum, result, currentGroup);
        }

        // Close final group
        if (currentGroup is not null)
            result.AddGroup(currentGroup);

        result.FinalizeErrors();
        return result;
    }

    private static bool IsGroupBoundary(object rn, GroupLayoutNode groupNode, GroupResult current)
    {
        // A group boundary occurs when the current record node is the first child of the group
        // and the group allows many (otherwise it's a single group that has already started).
        if (!groupNode.Cardinality.AllowMany) return false;
        var firstChild = groupNode.Children.FirstOrDefault(c => c is not GroupLayoutNode);
        return firstChild is not null && ReferenceEquals(firstChild, rn);
    }

    private object? TryMapNode(object rn, string rawLine, long lineNum, GroupResult? group)
    {
        try
        {
            return MapRecord(rn, rawLine);
        }
        catch (Exception ex)
        {
            var error = new FlatFlowError(
                lineNumber: lineNum,
                category:   ErrorCategory.Conversion,
                message:    ex.Message,
                rawLine:    rawLine,
                innerException: ex);

            var action = _opts.OnRecordError?.Invoke(error) ?? ErrorAction.Throw;
            if (action == ErrorAction.Throw) throw new FlatFlowException(error);
            if (action == ErrorAction.Collect)
            {
                group?.AddError(error);
            }
            return null;
        }
    }

    private static object MapRecord(object node, string rawLine)
    {
        // Use reflection to call the generic Map method on RecordLayoutNode<T>
        var nodeType    = node.GetType();
        var mapMethod   = nodeType.GetMethod("MapLine",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return mapMethod!.Invoke(node, new object[] { rawLine })!;
    }

    private static void DispatchToFileResult(object node, object record, FileResult result)
    {
        var nodeType  = node.GetType();
        var setMethod = typeof(FileResult).GetMethod("SetSingle",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var genMethod = setMethod!.MakeGenericMethod(nodeType.GetGenericArguments()[0]);
        genMethod.Invoke(result, new[] { record });
    }

    private static void DispatchToGroupResult(object node, object record, GroupResult group)
    {
        var typeArg  = node.GetType().GetGenericArguments()[0];
        var nodeType = node.GetType();
        var cardProp = nodeType.GetProperty("Cardinality")!;
        var card     = (Cardinality)cardProp.GetValue(node)!;

        if (card.AllowMany)
        {
            var addMany = typeof(GroupResult).GetMethod("AddMany",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(typeArg);
            addMany.Invoke(group, new[] { record });
        }
        else
        {
            var addSingle = typeof(GroupResult).GetMethod("AddSingle",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(typeArg);
            addSingle.Invoke(group, new[] { record });
        }
    }

    private sealed record NodeEntry(object Node, bool IsInGroup);

    private static List<NodeEntry> CollectAllRecordNodes(IReadOnlyList<ILayoutNode> nodes,
        bool inGroup = false)
    {
        var result = new List<NodeEntry>();
        foreach (var node in nodes)
        {
            if (node is GroupLayoutNode g)
                result.AddRange(CollectAllRecordNodes(g.Children, inGroup: true));
            else
                result.Add(new NodeEntry(node, inGroup));
        }
        return result;
    }

    private static IEnumerable<ILayoutNode> FlattenTopLevel(IReadOnlyList<ILayoutNode> nodes) =>
        nodes.Where(n => n is not GroupLayoutNode);

    public FileResult ReadPublic() => ReadFull();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _reader.Dispose();
    }
}
```

> The `HierarchicalFlatReader` above uses internal reflection to dispatch to generic methods. We need to add a `MapLine(string rawLine)` method to `RecordLayoutNode<T>` that tokenizes the line and calls `_mapper.Map(record)`. Add this to `RecordLayoutNode.cs`:

```csharp
// Add to RecordLayoutNode<T> in src/FlatFlow/Hierarchical/RecordLayoutNode.cs

internal T MapLine(string rawLine)
{
    RawRecord record;
    if (_schema is DelimitedSchema ds)
    {
        var tokenizer = new DelimitedTokenizer(ds.Delimiter, ds.QuoteChar);
        record = tokenizer.Tokenize(rawLine.AsSpan());
    }
    else
    {
        var fs = (FixedLengthSchema)_schema;
        var tokenizer = new FixedLengthTokenizer(fs);
        record = tokenizer.Tokenize(rawLine.AsSpan());
    }
    return Map(record);
}
```

> The public `Read()` method should delegate to `ReadFull()`. Replace the stub `Read()` implementation with:

```csharp
public FileResult Read() => ReadFull();
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatReaderTests" -v m
```

Expected: PASS — 3 tests. If tests fail due to the dispatch reflection, check `MapLine` is accessible and the `Cardinality` property path is correct.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs src/FlatFlow/Hierarchical/RecordLayoutNode.cs tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs
git commit -m "feat: HierarchicalFlatReader — aggregated Read() with group assembly (task 26)"
```

---

## Task 5: Sequence Validation + Cardinality Enforcement

**Files:**
- Modify: `src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs`
- Modify: `tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs

[Fact]
public void Read_MissingRequiredRecord_ThrowsSequenceError()
{
    // Layout requires at least one Detail; file has none
    var content = "H,header\nT,trailer\n";
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout());
    Action act = () => reader.Read();
    var ex = Assert.Throws<FlatFlowException>(act);
    Assert.Contains("Detail", ex.Message);
}

[Fact]
public void Read_AuditMode_CollectsSequenceError()
{
    var content = "H,header\nT,trailer\n"; // missing required Detail
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout(), LayoutOptions.AuditMode);
    var result = reader.Read();

    Assert.True(result.HasErrors);
    Assert.Single(result.Errors, e => e.Category == ErrorCategory.Sequence);
}

[Fact]
public void Read_OptionalRecordAbsent_NoError()
{
    var content = "D,42\n"; // no header or trailer — both optional
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout());
    var result = reader.Read();
    Assert.False(result.HasErrors);
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "SequenceError|MissingRequired|OptionalRecord" -v m
```

Expected: `MissingRequiredRecord` fails (no validation yet), `OptionalRecordAbsent` passes or fails depending on implementation.

- [ ] **Step 3: Add cardinality validation to `ReadFull()` in `HierarchicalFlatReader`**

After the main read loop completes (before `result.FinalizeErrors()`), add cardinality checks. Track counts per node during reading, then validate at end. Add a `Dictionary<object, int>` counter updated in the dispatch step:

```csharp
// Inside ReadFull(), after the while loop, before result.FinalizeErrors():

ValidateCardinality(_layout.Nodes, result, null, recordCounts);
```

Add the cardinality validation method:

```csharp
private void ValidateCardinality(
    IReadOnlyList<ILayoutNode> nodes,
    FileResult result,
    GroupResult? group,
    Dictionary<object, int> counts)
{
    foreach (var node in nodes)
    {
        if (node is GroupLayoutNode gn)
        {
            // Group-level validation done per group in the read loop
            continue;
        }

        int count = counts.TryGetValue(node, out var c) ? c : 0;
        var cardinality = node.Cardinality;

        if (cardinality.IsRequired && count == 0)
        {
            var typeName = node.GetType().GetGenericArguments()[0].Name;
            var error = new FlatFlowError(
                lineNumber: 0,
                category:   ErrorCategory.Sequence,
                message:    $"Record type '{typeName}' is required but was not found in the file.",
                rawLine:    string.Empty,
                recordType: typeName);

            var action = _opts.OnSequenceViolation?.Invoke(error) ?? ErrorAction.Throw;
            if (action == ErrorAction.Throw) throw new FlatFlowException(error);
            if (action == ErrorAction.Collect) result.AddError(error);
        }
    }
}
```

In the dispatch steps, increment `recordCounts[node]++` when a record is successfully mapped.

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatReaderTests" -v m
```

Expected: PASS — all hierarchical reader tests.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs
git commit -m "feat: HierarchicalFlatReader — cardinality + sequence validation (task 27)"
```

---

## Task 6: Streaming ReadFlattened() + Async

**Files:**
- Modify: `src/FlatFlow/Hierarchical/HierarchicalFlatReader.cs`
- Modify: `tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs

[Fact]
public void ReadFlattened_YieldsEntriesInOrder()
{
    var content = "H,header\nD,10\nD,20\nT,trailer\n";
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout());
    var entries = reader.ReadFlattened().ToList();

    Assert.Equal(4, entries.Count);
    Assert.IsType<FlatEntry<FileHeader>>(entries[0]);
    Assert.IsType<FlatEntry<Detail>>(entries[1]);
    Assert.IsType<FlatEntry<Detail>>(entries[2]);
    Assert.IsType<FlatEntry<FileTrailer>>(entries[3]);

    Assert.Equal(10, ((FlatEntry<Detail>)entries[1]).Record.Amount);
    Assert.Equal(20, ((FlatEntry<Detail>)entries[2]).Record.Amount);
}

[Fact]
public async Task ReadFlattenedAsync_YieldsEntries()
{
    var content = "H,header\nD,10\n";
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout());
    var entries = new List<FlatEntry>();
    await foreach (var entry in reader.ReadFlattenedAsync())
        entries.Add(entry);
    Assert.Equal(2, entries.Count);
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "ReadFlattened" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Add `ReadFlattened()` and `ReadFlattenedAsync()` to `HierarchicalFlatReader`**

```csharp
// Add to HierarchicalFlatReader.cs

/// <summary>
/// Streaming read — yields one <see cref="FlatEntry"/> per identified record.
/// Does not assemble into FileResult; sequence validation deferred until end.
/// </summary>
public IEnumerable<FlatEntry> ReadFlattened()
{
    var allNodes = CollectAllRecordNodes(_layout.Nodes);
    long lineNum = 0;
    var counts   = new Dictionary<object, int>();

    string? line;
    while ((line = _reader.ReadLine()) is not null)
    {
        lineNum++;
        if (line.Length == 0) continue;
        var span = line.AsSpan();

        bool identified = false;
        foreach (var (node, _) in allNodes)
        {
            var rn = node as dynamic;  // ILayoutNode with Identify method
            if (!((ILayoutNode)node is RecordLayoutNode<> matched)) continue;
            // Use the generic dispatch helper
            if (!IdentifyNode(node, span)) continue;

            identified = true;
            counts.TryGetValue(node, out var prev);
            counts[node] = prev + 1;

            object? record = null;
            try { record = MapRecord(node, line); }
            catch (Exception ex)
            {
                HandleRecordError(ex, line, lineNum);
                continue;
            }

            yield return CreateEntry(node, record, lineNum);
            break;
        }

        if (!identified)
        {
            var dummyResult = new FileResult();
            HandleUnknownRecord(line, lineNum, dummyResult, null);
        }
    }
}

private static bool IdentifyNode(object node, ReadOnlySpan<char> span)
{
    var identifyMethod = node.GetType()
        .GetMethod("Identify", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
    // Span can't be passed via reflection — use delegate approach
    return (bool)identifyMethod!.Invoke(node, new object[] { span.ToString() })!;
}
```

> **Note:** `ReadOnlySpan<char>` cannot be passed through reflection. The `IdentifyNode` helper should either convert to string (one allocation per line, acceptable for streaming mode) or use a delegate cached at build time. The cleanest approach is to add an `IdentifyString(string line)` method to `RecordLayoutNode<T>` that wraps the span predicate:

```csharp
// Add to RecordLayoutNode<T>
internal bool IdentifyString(string line) => _identifier(line.AsSpan());
```

Then in `IdentifyNode`:

```csharp
private static bool IdentifyNode(object node, string line)
{
    var method = node.GetType().GetMethod("IdentifyString",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    return (bool)method!.Invoke(node, new object[] { line })!;
}
```

And in `ReadFlattened`, pass `line` (string) instead of `span`.

For `CreateEntry`:

```csharp
private static FlatEntry CreateEntry(object node, object record, long lineNum)
{
    var typeArg    = node.GetType().GetGenericArguments()[0];
    var entryType  = typeof(FlatEntry<>).MakeGenericType(typeArg);
    var entry      = (FlatEntry)Activator.CreateInstance(entryType)!;
    entryType.GetProperty("Record")!.SetValue(entry, record);
    entryType.GetProperty("LineNumber")!.SetValue(entry, lineNum);
    return entry;
}
```

> Since `FlatEntry<T>` uses `required` init, use an object initializer via reflection or switch to a constructor. Simplify `FlatEntry<T>` to have a constructor:

```csharp
// Update FlatEntry<T> to have a constructor instead of required init:
public sealed class FlatEntry<T> : FlatEntry
{
    public FlatEntry(T record, long lineNumber)
    {
        Record     = record;
        LineNumber = lineNumber;
    }
    public T Record { get; }
}
```

Update `CreateEntry` accordingly:

```csharp
private static FlatEntry CreateEntry(object node, object record, long lineNum)
{
    var typeArg    = node.GetType().GetGenericArguments()[0];
    var entryType  = typeof(FlatEntry<>).MakeGenericType(typeArg);
    return (FlatEntry)Activator.CreateInstance(entryType, record, lineNum)!;
}
```

And add `ReadFlattenedAsync`:

```csharp
public async IAsyncEnumerable<FlatEntry> ReadFlattenedAsync(
    [System.Runtime.CompilerServices.EnumeratorCancellation]
    System.Threading.CancellationToken cancellationToken = default)
{
    foreach (var entry in ReadFlattened())
    {
        cancellationToken.ThrowIfCancellationRequested();
        yield return entry;
        await Task.Yield();
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatReaderTests" -v m
```

Expected: PASS — all hierarchical reader tests.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/Hierarchical/ tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs
git commit -m "feat: HierarchicalFlatReader — streaming ReadFlattened() + ReadFlattenedAsync() (task 28)"
```

---

## Task 7: HierarchicalFlatWriter

**Files:**
- Create: `src/FlatFlow/Hierarchical/HierarchicalFlatWriter.cs`
- Create: `tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatWriterTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatWriterTests.cs
using System.Text;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;
using Xunit;

namespace FlatFlow.Tests.Hierarchical;

public class HierarchicalFlatWriterTests
{
    [DelimitedRecord(',')]
    private sealed class FileHeader  { [Field(1)] public string Code { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class Detail      { [Field(1)] public int Amount { get; set; } }

    [DelimitedRecord(',')]
    private sealed class FileTrailer { [Field(1)] public string Code { get; set; } = ""; }

    private static FileLayoutDefinition SimpleLayout() =>
        FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Record<Detail>(r => r
                .Required().Many()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'D'))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

    [Fact]
    public void Write_ProducesCorrectOutput()
    {
        var stream = new MemoryStream();
        using (var writer = new HierarchicalFlatWriter(stream, SimpleLayout(),
            writerOptions: new WriterOptions { NewLine = NewLineStyle.Lf }))
        {
            writer.Write(w =>
            {
                w.Write(new FileHeader { Code = "header" });
                w.Write(new Detail { Amount = 10 });
                w.Write(new Detail { Amount = 20 });
                w.Write(new FileTrailer { Code = "trailer" });
            });
        }

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("header\n10\n20\ntrailer\n", output);
    }

    [Fact]
    public void Write_WithGroups_ProducesCorrectOutput()
    {
        var layout = FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Group(g => g
                .Optional().Many()
                .Record<Detail>(r => r
                    .Required().Many()
                    .IdentifiedBy(line => line.Length > 0 && line[0] == 'D')))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

        var stream = new MemoryStream();
        using (var writer = new HierarchicalFlatWriter(stream, layout,
            writerOptions: new WriterOptions { NewLine = NewLineStyle.Lf }))
        {
            writer.Write(w =>
            {
                w.Write(new FileHeader { Code = "header" });
                w.BeginGroup();
                w.Write(new Detail { Amount = 10 });
                w.Write(new Detail { Amount = 20 });
                w.EndGroup();
                w.BeginGroup();
                w.Write(new Detail { Amount = 30 });
                w.EndGroup();
                w.Write(new FileTrailer { Code = "trailer" });
            });
        }

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("header\n10\n20\n30\ntrailer\n", output);
    }
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatWriterTests" -v m
```

Expected: compilation failure.

- [ ] **Step 3: Create `IHierarchicalWriter` + `HierarchicalFlatWriter`**

```csharp
// src/FlatFlow/Hierarchical/HierarchicalFlatWriter.cs
using FlatFlow.Mapping;

namespace FlatFlow.Hierarchical;

public interface IHierarchicalWriter
{
    void Write<T>(T record) where T : new();
    void BeginGroup();
    void EndGroup();
}

/// <summary>
/// Writes multi-record-type flat files in sequence order defined by a <see cref="FileLayoutDefinition"/>.
/// </summary>
public sealed class HierarchicalFlatWriter : IDisposable
{
    private readonly FileLayoutDefinition _layout;
    private readonly WriterOptions _writerOptions;
    private readonly Stream _stream;
    private bool _disposed;

    public HierarchicalFlatWriter(Stream stream, FileLayoutDefinition layout,
        WriterOptions? writerOptions = null)
    {
        _stream        = stream;
        _layout        = layout;
        _writerOptions = writerOptions ?? WriterOptions.Default;
    }

    public void Write(Action<IHierarchicalWriter> callback)
    {
        var writer = new WriterContext(_stream, _layout, _writerOptions);
        callback(writer);
        writer.Flush();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
    }

    private sealed class WriterContext : IHierarchicalWriter
    {
        private readonly Stream _stream;
        private readonly WriterOptions _opts;

        // Cache schema + mapper per type
        private readonly Dictionary<Type, (object Schema, object Mapper)> _cache = new();

        internal WriterContext(Stream stream, FileLayoutDefinition layout, WriterOptions opts)
        {
            _stream = stream;
            _opts   = opts;
        }

        public void Write<T>(T record) where T : new()
        {
            var (schema, mapper) = GetOrBuildSchemaAndMapper<T>();
            var typedMapper = (CompiledMapper<T>)mapper;
            string[] fields = typedMapper.Unmap(record);

            using var rawWriter = schema is DelimitedSchema ds
                ? new RawFlatWriter(_stream, ds, _opts, leaveOpen: true)
                : new RawFlatWriter(_stream, (FixedLengthSchema)schema, _opts, leaveOpen: true);
            rawWriter.WriteRecord(fields);
        }

        public void BeginGroup() { /* groups are implicit in Write order */ }
        public void EndGroup()   { /* groups are implicit in Write order */ }

        internal void Flush() { _stream.Flush(); }

        private (object Schema, object Mapper) GetOrBuildSchemaAndMapper<T>() where T : new()
        {
            var type = typeof(T);
            if (_cache.TryGetValue(type, out var cached)) return cached;

            object schema;
            object mapper;

            if (type.GetCustomAttribute<FlatFlow.Attributes.DelimitedRecordAttribute>() is not null)
            {
                var s = AttributeSchemaBuilder.BuildDelimited<T>();
                schema = s;
                mapper = ReflectionMapperBuilder.Build<T>(s);
            }
            else if (type.GetCustomAttribute<FlatFlow.Attributes.FixedLengthRecordAttribute>() is not null)
            {
                var s = AttributeSchemaBuilder.BuildFixedLength<T>();
                schema = s;
                mapper = ReflectionMapperBuilder.Build<T>(s);
            }
            else
            {
                throw new FlatFlowException(
                    $"Type '{type.Name}' has no record attribute. Annotate with [DelimitedRecord] or [FixedLengthRecord].");
            }

            _cache[type] = (schema, mapper);
            return (schema, mapper);
        }
    }
}
```

> `RawFlatWriter` needs a `leaveOpen: bool` constructor parameter so writing doesn't close the underlying stream between records. Add this parameter to both `RawFlatWriter` constructors in `src/FlatFlow/Raw/RawFlatWriter.cs`:

```csharp
// Modify both RawFlatWriter constructors to accept leaveOpen
public RawFlatWriter(Stream stream, DelimitedSchema schema, WriterOptions? options = null,
    bool leaveOpen = false)
{
    _opts = options ?? WriterOptions.Default;
    _delimitedSchema = schema;
    _writer = new StreamWriter(stream, _opts.Encoding, bufferSize: 4096, leaveOpen: leaveOpen);
    _writer.NewLine = ResolveNewLine(_opts.NewLine);
}

public RawFlatWriter(Stream stream, FixedLengthSchema schema, WriterOptions? options = null,
    bool leaveOpen = false)
{
    // ... same pattern
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test tests/FlatFlow.Tests --filter "FullyQualifiedName~HierarchicalFlatWriterTests" -v m
```

Expected: PASS — 2 tests.

- [ ] **Step 5: Run full test suite**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/FlatFlow/Hierarchical/HierarchicalFlatWriter.cs src/FlatFlow/Raw/RawFlatWriter.cs tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatWriterTests.cs
git commit -m "feat: HierarchicalFlatWriter — Write() + BeginGroup()/EndGroup() (task 29)"
```

---

## Task 8: Hierarchical Round-Trip + Audit Mode

**Files:**
- Modify: `tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs`

- [ ] **Step 1: Write the failing tests**

```csharp
// Append to tests/FlatFlow.Tests/Hierarchical/HierarchicalFlatReaderTests.cs

[Fact]
public void RoundTrip_WriteAndReadBack()
{
    var layout = SimpleLayout();
    var stream = new MemoryStream();

    using (var writer = new HierarchicalFlatWriter(stream, layout,
        writerOptions: new WriterOptions { NewLine = NewLineStyle.Lf }))
    {
        writer.Write(w =>
        {
            w.Write(new FileHeader { Code = "header" });
            w.Write(new Detail { Amount = 42 });
            w.Write(new FileTrailer { Code = "trailer" });
        });
    }

    stream.Position = 0;
    using var reader = new HierarchicalFlatReader(stream, layout);
    var result = reader.Read();

    Assert.False(result.HasErrors);
    Assert.Equal("header", result.Get<FileHeader>()!.Code);
    Assert.Equal("trailer", result.Get<FileTrailer>()!.Code);
}

[Fact]
public void AuditMode_ReturnsAllErrorsWithLineNumbers()
{
    // File has an unknown record and a bad conversion on Detail
    var content = "H,header\nX,unknown\nD,not-a-number\nT,trailer\n";
    using var reader = new HierarchicalFlatReader(Lines(content), SimpleLayout(), LayoutOptions.AuditMode);
    var result = reader.Read();

    Assert.True(result.HasErrors);
    Assert.Contains(result.Errors, e => e.Category == ErrorCategory.UnknownRecord);
    Assert.Contains(result.Errors, e => e.Category == ErrorCategory.Conversion);
    // Errors ordered by line number
    var lineNums = result.Errors.Select(e => e.LineNumber).ToList();
    Assert.Equal(lineNums, lineNums.OrderBy(n => n).ToList());
}
```

- [ ] **Step 2: Run to verify tests fail**

```bash
dotnet test tests/FlatFlow.Tests --filter "RoundTrip_WriteAndReadBack|AuditMode_Returns" -v m
```

Expected: FAIL.

- [ ] **Step 3: Fix any issues revealed by the tests**

If round-trip fails, verify the delimiter used by `FileHeader.Code = "header"` matches the identification predicate (`line[0] == 'H'`). The delimited schema for `FileHeader` uses `','` as delimiter, so the raw output for `new FileHeader { Code = "header" }` is `"header"` (one field — no comma needed). The identification predicate `line[0] == 'H'` checks `'h'` in `"header"` — this is lowercase 'h', not uppercase 'H'. Update the test data or predicate so the first character matches: use `Code = "Header"` (capital H) or update the predicate to case-insensitive.

- [ ] **Step 4: Run all tests**

```bash
dotnet test tests/FlatFlow.Tests -v m
```

Expected: All tests pass.

- [ ] **Step 5: Commit**

```bash
git add tests/FlatFlow.Tests/Hierarchical/
git commit -m "test: hierarchical round-trip + audit mode error collection"
```
