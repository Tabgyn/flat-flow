# FlatFlow — Plan 1: Core Foundation (Layers 1 & 2)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the solution scaffold, core shared types, the schema model, built-in type converters, and the span-based tokenizers (Layer 1 + Layer 2) — the foundation every higher layer compiles against.

**Architecture:** Three-layer library. Plan 1 delivers Layers 1 and 2: the raw tokenizers that slice `ReadOnlySpan<char>` fields from a text stream, and the schema/converter model that describes how fields are named, typed, and converted. No object mapping, no attributes, no source generators in this plan — those land in Plans 2–4.

**Tech Stack:** .NET 8 / netstandard2.1 multi-targeting, xUnit 2, FluentAssertions, BenchmarkDotNet, `ArrayPool<char>`, `System.Buffers`.

---

## File Map

```
flat-flow/
├── FlatFlow.sln
├── src/
│   ├── FlatFlow/
│   │   ├── FlatFlow.csproj
│   │   ├── Core/
│   │   │   ├── ErrorAction.cs            — enum: Throw | Skip | Collect
│   │   │   ├── FlatFlowError.cs          — immutable error record
│   │   │   ├── FlatFlowException.cs      — base exception
│   │   │   ├── FlatFlowResult.cs         — FlatFlowResult<T> discriminated union
│   │   │   └── ITypeConverter.cs         — ITypeConverter<T> interface
│   │   ├── Converters/
│   │   │   ├── Int32Converter.cs
│   │   │   ├── Int64Converter.cs
│   │   │   ├── DecimalConverter.cs
│   │   │   ├── DoubleConverter.cs
│   │   │   ├── SingleConverter.cs
│   │   │   ├── BooleanConverter.cs
│   │   │   ├── DateTimeConverter.cs
│   │   │   ├── DateOnlyConverter.cs
│   │   │   ├── TimeOnlyConverter.cs
│   │   │   ├── GuidConverter.cs
│   │   │   ├── CharConverter.cs
│   │   │   ├── StringConverter.cs
│   │   │   ├── EnumConverter.cs
│   │   │   └── ConverterRegistry.cs      — type → ITypeConverter<T> lookup
│   │   ├── Schema/
│   │   │   ├── Alignment.cs              — enum: Left | Right
│   │   │   ├── FieldDescriptor.cs        — immutable field description
│   │   │   ├── SchemaBase.cs             — shared validation logic
│   │   │   ├── DelimitedSchema.cs        — fluent builder + immutable schema
│   │   │   └── FixedLengthSchema.cs      — fluent builder + immutable schema
│   │   ├── Tokenizer/
│   │   │   ├── TokenizerState.cs         — enum: Normal | InQuote | EscapedQuote
│   │   │   ├── RawRecord.cs              — span-indexed record (field count + offsets)
│   │   │   ├── DelimitedTokenizer.cs     — state-machine delimited parser
│   │   │   └── FixedLengthTokenizer.cs   — slice-based fixed-length parser
│   │   └── Raw/
│   │       ├── ReaderOptions.cs
│   │       ├── WriterOptions.cs
│   │       ├── NewLineStyle.cs
│   │       ├── TruncationPolicy.cs
│   │       ├── RawFlatReader.cs          — IEnumerable<RawRecord> over TextReader
│   │       └── RawFlatWriter.cs          — writes ReadOnlySpan<char> fields to TextWriter
│   └── FlatFlow.Attributes/
│       └── FlatFlow.Attributes.csproj    — empty stub, populated in Plan 3
└── tests/
    └── FlatFlow.Tests/
        ├── FlatFlow.Tests.csproj
        ├── Converters/
        │   ├── Int32ConverterTests.cs
        │   ├── BooleanConverterTests.cs
        │   ├── DateTimeConverterTests.cs
        │   └── EnumConverterTests.cs
        ├── Schema/
        │   ├── DelimitedSchemaTests.cs
        │   └── FixedLengthSchemaTests.cs
        ├── Tokenizer/
        │   ├── DelimitedTokenizerTests.cs
        │   └── FixedLengthTokenizerTests.cs
        └── Raw/
            ├── RawFlatReaderTests.cs
            └── RawFlatWriterTests.cs
```

---

## Task 1: Solution & Project Scaffold

**Files:**
- Create: `FlatFlow.sln`
- Create: `src/FlatFlow/FlatFlow.csproj`
- Create: `src/FlatFlow.Attributes/FlatFlow.Attributes.csproj`
- Create: `tests/FlatFlow.Tests/FlatFlow.Tests.csproj`
- Create: `Directory.Build.props`
- Create: `Directory.Packages.props`
- Create: `.editorconfig`

- [ ] **Step 1: Create solution and projects**

```bash
cd /path/to/flat-flow

dotnet new sln -n FlatFlow

dotnet new classlib -n FlatFlow         -o src/FlatFlow         -f netstandard2.1
dotnet new classlib -n FlatFlow.Attributes -o src/FlatFlow.Attributes -f netstandard2.1
dotnet new xunit    -n FlatFlow.Tests   -o tests/FlatFlow.Tests  -f net8.0

dotnet sln add src/FlatFlow/FlatFlow.csproj
dotnet sln add src/FlatFlow.Attributes/FlatFlow.Attributes.csproj
dotnet sln add tests/FlatFlow.Tests/FlatFlow.Tests.csproj

dotnet add tests/FlatFlow.Tests/FlatFlow.Tests.csproj reference src/FlatFlow/FlatFlow.csproj
```

- [ ] **Step 2: Create `Directory.Build.props`**

```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <Authors>FlatFlow Contributors</Authors>
    <RepositoryUrl>https://github.com/your-org/flat-flow</RepositoryUrl>
  </PropertyGroup>
</Project>
```

- [ ] **Step 3: Create `Directory.Packages.props`**

```xml
<!-- Directory.Packages.props -->
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Include="xunit"                        Version="2.9.0" />
    <PackageVersion Include="xunit.runner.visualstudio"    Version="2.8.2" />
    <PackageVersion Include="Microsoft.NET.Test.Sdk"       Version="17.10.0" />
    <PackageVersion Include="System.Buffers"               Version="4.5.1" />
    <PackageVersion Include="System.Memory"                Version="4.5.5" />
  </ItemGroup>
</Project>
```

- [ ] **Step 4: Update `FlatFlow.csproj` to multi-target**

Replace the generated csproj content:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>netstandard2.1;net8.0</TargetFrameworks>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
  </PropertyGroup>
  <ItemGroup Condition="'$(TargetFramework)' == 'netstandard2.1'">
    <PackageReference Include="System.Buffers" />
    <PackageReference Include="System.Memory" />
  </ItemGroup>
</Project>
```

- [ ] **Step 5: Update `FlatFlow.Tests.csproj`**

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" />
    <PackageReference Include="xunit" />
    <PackageReference Include="xunit.runner.visualstudio" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\src\FlatFlow\FlatFlow.csproj" />
  </ItemGroup>
</Project>
```

- [ ] **Step 6: Delete generated stub files**

```bash
rm src/FlatFlow/Class1.cs
rm src/FlatFlow.Attributes/Class1.cs
rm tests/FlatFlow.Tests/UnitTest1.cs
```

- [ ] **Step 7: Verify build**

```bash
dotnet build FlatFlow.sln
```

Expected: `Build succeeded. 0 Warning(s). 0 Error(s).`

- [ ] **Step 8: Commit**

```bash
git add .
git commit -m "chore: solution scaffold — FlatFlow, FlatFlow.Attributes, FlatFlow.Tests"
```

---

## Task 2: Core Types

**Files:**
- Create: `src/FlatFlow/Core/ErrorAction.cs`
- Create: `src/FlatFlow/Core/FlatFlowError.cs`
- Create: `src/FlatFlow/Core/FlatFlowException.cs`
- Create: `src/FlatFlow/Core/FlatFlowResult.cs`
- Create: `src/FlatFlow/Core/ITypeConverter.cs`

No tests yet — these are pure data types. Tests arrive when converters and schema use them.

- [ ] **Step 1: Create `ErrorAction.cs`**

```csharp
// src/FlatFlow/Core/ErrorAction.cs
namespace FlatFlow;

/// <summary>Determines what happens when a record-level error occurs during reading.</summary>
public enum ErrorAction
{
    /// <summary>Rethrow the error as a <see cref="FlatFlowException"/> immediately (default).</summary>
    Throw,

    /// <summary>Discard the offending record and continue reading.</summary>
    Skip,

    /// <summary>Discard the record, add the error to the reader's Errors list, and continue.</summary>
    Collect,
}
```

- [ ] **Step 2: Create `FlatFlowError.cs`**

```csharp
// src/FlatFlow/Core/FlatFlowError.cs
namespace FlatFlow;

/// <summary>Categorises the kind of error that produced a <see cref="FlatFlowError"/>.</summary>
public enum ErrorCategory
{
    Parse,
    Conversion,
    Sequence,
    Validation,
    UnknownRecord,
}

/// <summary>Immutable description of a single record-level error.</summary>
public sealed class FlatFlowError
{
    /// <param name="lineNumber">1-based line number in the source file.</param>
    /// <param name="category">Error category.</param>
    /// <param name="message">Human-readable description.</param>
    /// <param name="rawLine">Full raw line from the source file.</param>
    /// <param name="recordType">Name of the record type being processed, if known.</param>
    /// <param name="fieldName">Field name being parsed when the error occurred, if applicable.</param>
    /// <param name="fieldIndex">0-based field index, if applicable.</param>
    /// <param name="rawValue">Raw field value as string, if applicable.</param>
    /// <param name="recordIndex">0-based record index in the file.</param>
    /// <param name="groupIndex">Group index for hierarchical reads, if applicable.</param>
    /// <param name="innerException">Original exception, if applicable.</param>
    public FlatFlowError(
        long lineNumber,
        ErrorCategory category,
        string message,
        string rawLine,
        string? recordType = null,
        string? fieldName = null,
        int? fieldIndex = null,
        string? rawValue = null,
        long recordIndex = 0,
        int? groupIndex = null,
        Exception? innerException = null)
    {
        LineNumber = lineNumber;
        Category = category;
        Message = message;
        RawLine = rawLine;
        RecordType = recordType;
        FieldName = fieldName;
        FieldIndex = fieldIndex;
        RawValue = rawValue;
        RecordIndex = recordIndex;
        GroupIndex = groupIndex;
        InnerException = innerException;
    }

    public long LineNumber { get; }
    public ErrorCategory Category { get; }
    public string Message { get; }
    public string RawLine { get; }
    public string? RecordType { get; }
    public string? FieldName { get; }
    public int? FieldIndex { get; }
    public string? RawValue { get; }
    public long RecordIndex { get; }
    public int? GroupIndex { get; }
    public Exception? InnerException { get; }

    public override string ToString() =>
        $"[Line {LineNumber}][{Category}] {Message}" +
        (FieldName is not null ? $" (field: {FieldName})" : string.Empty);
}
```

- [ ] **Step 3: Create `FlatFlowException.cs`**

```csharp
// src/FlatFlow/Core/FlatFlowException.cs
namespace FlatFlow;

/// <summary>Thrown when a fatal error occurs during reading or writing.</summary>
public sealed class FlatFlowException : Exception
{
    public FlatFlowException(FlatFlowError error)
        : base(error.ToString(), error.InnerException)
    {
        Error = error;
    }

    public FlatFlowException(string message) : base(message) { Error = null; }

    /// <summary>The structured error that triggered this exception, if available.</summary>
    public FlatFlowError? Error { get; }
}
```

- [ ] **Step 4: Create `FlatFlowResult.cs`**

```csharp
// src/FlatFlow/Core/FlatFlowResult.cs
namespace FlatFlow;

/// <summary>
/// Per-record discriminated union — either a successfully parsed value or an error.
/// Produced by <c>FlatReader&lt;T&gt;.ReadResults()</c>.
/// </summary>
public readonly struct FlatFlowResult<T>
{
    private FlatFlowResult(T value)
    {
        IsSuccess = true;
        Value = value;
        Error = null;
    }

    private FlatFlowResult(FlatFlowError error)
    {
        IsSuccess = false;
        Value = default!;
        Error = error;
    }

    public bool IsSuccess { get; }

    /// <summary>Valid when <see cref="IsSuccess"/> is <c>true</c>.</summary>
    public T Value { get; }

    /// <summary>Valid when <see cref="IsSuccess"/> is <c>false</c>.</summary>
    public FlatFlowError? Error { get; }

    public void Deconstruct(out bool isSuccess, out T value, out FlatFlowError? error)
    {
        isSuccess = IsSuccess;
        value = Value;
        error = Error;
    }

    public static FlatFlowResult<T> Ok(T value) => new(value);
    public static FlatFlowResult<T> Fail(FlatFlowError error) => new(error);
}
```

- [ ] **Step 5: Create `ITypeConverter.cs`**

```csharp
// src/FlatFlow/Core/ITypeConverter.cs
namespace FlatFlow;

/// <summary>
/// Converts between <see cref="ReadOnlySpan{T}"/> field values and a CLR type.
/// Implementations must be stateless and thread-safe.
/// </summary>
public interface ITypeConverter<T>
{
    /// <summary>
    /// Parses <paramref name="span"/> into a value of type <typeparamref name="T"/>.
    /// Throw <see cref="FormatException"/> or <see cref="OverflowException"/> on failure;
    /// the caller wraps these in a <see cref="FlatFlowError"/>.
    /// </summary>
    T Parse(ReadOnlySpan<char> span);

    /// <summary>
    /// Formats <paramref name="value"/> into <paramref name="destination"/>.
    /// Returns the number of characters written.
    /// </summary>
    int Format(T value, Span<char> destination);

    /// <summary>Maximum characters <see cref="Format"/> may write. Used to size the buffer.</summary>
    int MaxFormattedLength { get; }
}
```

- [ ] **Step 6: Build to confirm no errors**

```bash
dotnet build src/FlatFlow/FlatFlow.csproj
```

Expected: `Build succeeded. 0 Warning(s). 0 Error(s).`

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/Core/
git commit -m "feat: core types — ErrorAction, FlatFlowError, FlatFlowException, FlatFlowResult<T>, ITypeConverter<T>"
```

---

## Task 3: Built-in Type Converters

**Files:**
- Create: `src/FlatFlow/Converters/Int32Converter.cs`
- Create: `src/FlatFlow/Converters/Int64Converter.cs`
- Create: `src/FlatFlow/Converters/DecimalConverter.cs`
- Create: `src/FlatFlow/Converters/DoubleConverter.cs`
- Create: `src/FlatFlow/Converters/SingleConverter.cs`
- Create: `src/FlatFlow/Converters/BooleanConverter.cs`
- Create: `src/FlatFlow/Converters/DateTimeConverter.cs`
- Create: `src/FlatFlow/Converters/DateOnlyConverter.cs`
- Create: `src/FlatFlow/Converters/TimeOnlyConverter.cs`
- Create: `src/FlatFlow/Converters/GuidConverter.cs`
- Create: `src/FlatFlow/Converters/CharConverter.cs`
- Create: `src/FlatFlow/Converters/StringConverter.cs`
- Create: `src/FlatFlow/Converters/EnumConverter.cs`
- Create: `src/FlatFlow/Converters/ConverterRegistry.cs`
- Create: `tests/FlatFlow.Tests/Converters/Int32ConverterTests.cs`
- Create: `tests/FlatFlow.Tests/Converters/BooleanConverterTests.cs`
- Create: `tests/FlatFlow.Tests/Converters/DateTimeConverterTests.cs`
- Create: `tests/FlatFlow.Tests/Converters/EnumConverterTests.cs`

- [ ] **Step 1: Write failing converter tests**

```csharp
// tests/FlatFlow.Tests/Converters/Int32ConverterTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Converters;

public class Int32ConverterTests
{
    private readonly Int32Converter _sut = new();

    [Theory]
    [InlineData("0",    0)]
    [InlineData("1",    1)]
    [InlineData("-1",  -1)]
    [InlineData("2147483647",  int.MaxValue)]
    [InlineData("-2147483648", int.MinValue)]
    public void Parse_ValidInput_ReturnsValue(string input, int expected)
    {
        Assert.Equal(expected, _sut.Parse(input.AsSpan()));
    }

    [Theory]
    [InlineData("  42  ", 42)]   // whitespace trimmed by caller — converter sees trimmed span
    public void Parse_TrimmedInput_ReturnsValue(string input, int expected)
    {
        Assert.Equal(expected, _sut.Parse(input.Trim().AsSpan()));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("9999999999")]
    public void Parse_InvalidInput_Throws(string input)
    {
        Assert.ThrowsAny<Exception>(() => _sut.Parse(input.AsSpan()));
    }

    [Theory]
    [InlineData(0,   "0")]
    [InlineData(42,  "42")]
    [InlineData(-1,  "-1")]
    public void Format_ValidValue_WritesExpectedChars(int value, string expected)
    {
        Span<char> buf = stackalloc char[_sut.MaxFormattedLength];
        int written = _sut.Format(value, buf);
        Assert.Equal(expected, buf[..written].ToString());
    }
}
```

```csharp
// tests/FlatFlow.Tests/Converters/BooleanConverterTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Converters;

public class BooleanConverterTests
{
    private readonly BooleanConverter _sut = new();

    [Theory]
    [InlineData("true",  true)]
    [InlineData("True",  true)]
    [InlineData("TRUE",  true)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("FALSE", false)]
    public void Parse_ValidInput_ReturnsValue(string input, bool expected)
    {
        Assert.Equal(expected, _sut.Parse(input.AsSpan()));
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("1")]
    [InlineData("")]
    public void Parse_InvalidInput_Throws(string input)
    {
        Assert.ThrowsAny<Exception>(() => _sut.Parse(input.AsSpan()));
    }

    [Theory]
    [InlineData(true,  "True")]
    [InlineData(false, "False")]
    public void Format_WritesExpectedChars(bool value, string expected)
    {
        Span<char> buf = stackalloc char[_sut.MaxFormattedLength];
        int written = _sut.Format(value, buf);
        Assert.Equal(expected, buf[..written].ToString());
    }
}
```

```csharp
// tests/FlatFlow.Tests/Converters/DateTimeConverterTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Converters;

public class DateTimeConverterTests
{
    private readonly DateTimeConverter _sut = new();

    [Fact]
    public void Parse_Iso8601_ReturnsDateTime()
    {
        var result = _sut.Parse("2024-03-15T10:30:00".AsSpan());
        Assert.Equal(new DateTime(2024, 3, 15, 10, 30, 0, DateTimeKind.Unspecified), result);
    }

    [Fact]
    public void Parse_InvalidInput_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => _sut.Parse("not-a-date".AsSpan()));
    }

    [Fact]
    public void Format_WritesIso8601()
    {
        var dt = new DateTime(2024, 3, 15, 10, 30, 0, DateTimeKind.Unspecified);
        Span<char> buf = stackalloc char[_sut.MaxFormattedLength];
        int written = _sut.Format(dt, buf);
        Assert.Equal("2024-03-15T10:30:00.0000000", buf[..written].ToString());
    }

    [Fact]
    public void CustomFormat_ParseAndFormat_RoundTrip()
    {
        var sut = new DateTimeConverter("yyyyMMdd");
        var result = sut.Parse("20240315".AsSpan());
        Assert.Equal(new DateTime(2024, 3, 15), result);

        Span<char> buf = stackalloc char[sut.MaxFormattedLength];
        int written = sut.Format(result, buf);
        Assert.Equal("20240315", buf[..written].ToString());
    }
}
```

```csharp
// tests/FlatFlow.Tests/Converters/EnumConverterTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Converters;

public class EnumConverterTests
{
    private enum Color { Red, Green, Blue }

    private readonly EnumConverter<Color> _sut = new();

    [Theory]
    [InlineData("Red",   Color.Red)]
    [InlineData("Green", Color.Green)]
    [InlineData("Blue",  Color.Blue)]
    [InlineData("red",   Color.Red)]   // case-insensitive
    public void Parse_ValidInput_ReturnsValue(string input, Color expected)
    {
        Assert.Equal(expected, _sut.Parse(input.AsSpan()));
    }

    [Fact]
    public void Parse_InvalidInput_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => _sut.Parse("Purple".AsSpan()));
    }

    [Theory]
    [InlineData(Color.Red,   "Red")]
    [InlineData(Color.Green, "Green")]
    public void Format_WritesEnumName(Color value, string expected)
    {
        Span<char> buf = stackalloc char[_sut.MaxFormattedLength];
        int written = _sut.Format(value, buf);
        Assert.Equal(expected, buf[..written].ToString());
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~Converters" -v m
```

Expected: Compile error — `Int32Converter`, `BooleanConverter`, etc. not found.

- [ ] **Step 3: Implement numeric converters**

```csharp
// src/FlatFlow/Converters/Int32Converter.cs
namespace FlatFlow;

public sealed class Int32Converter : ITypeConverter<int>
{
    public int MaxFormattedLength => 11; // -2147483648

    public int Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return int.Parse(span, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return int.Parse(span.ToString(), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(int value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written,
            provider: System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/Int64Converter.cs
namespace FlatFlow;

public sealed class Int64Converter : ITypeConverter<long>
{
    public int MaxFormattedLength => 20; // -9223372036854775808

    public long Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return long.Parse(span, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return long.Parse(span.ToString(), System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(long value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written,
            provider: System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/DecimalConverter.cs
namespace FlatFlow;

public sealed class DecimalConverter : ITypeConverter<decimal>
{
    public int MaxFormattedLength => 31; // sign + 28 digits + decimal point + exponent

    public decimal Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return decimal.Parse(span, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return decimal.Parse(span.ToString(), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(decimal value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written,
            provider: System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/DoubleConverter.cs
namespace FlatFlow;

public sealed class DoubleConverter : ITypeConverter<double>
{
    public int MaxFormattedLength => 32;

    public double Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return double.Parse(span, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return double.Parse(span.ToString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(double value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, "G",
            System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/SingleConverter.cs
namespace FlatFlow;

public sealed class SingleConverter : ITypeConverter<float>
{
    public int MaxFormattedLength => 16;

    public float Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return float.Parse(span, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#else
        return float.Parse(span.ToString(), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture);
#endif
    }

    public int Format(float value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, "G",
            System.Globalization.CultureInfo.InvariantCulture);
        return written;
#else
        var s = value.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

- [ ] **Step 4: Implement remaining converters**

```csharp
// src/FlatFlow/Converters/BooleanConverter.cs
namespace FlatFlow;

public sealed class BooleanConverter : ITypeConverter<bool>
{
    public int MaxFormattedLength => 5; // "False"

    public bool Parse(ReadOnlySpan<char> span)
    {
        if (span.Equals("true".AsSpan(),  StringComparison.OrdinalIgnoreCase)) return true;
        if (span.Equals("false".AsSpan(), StringComparison.OrdinalIgnoreCase)) return false;
        throw new FormatException($"Cannot convert '{span.ToString()}' to Boolean. Expected 'true' or 'false'.");
    }

    public int Format(bool value, Span<char> destination)
    {
        var s = value ? "True" : "False";
        s.AsSpan().CopyTo(destination);
        return s.Length;
    }
}
```

```csharp
// src/FlatFlow/Converters/DateTimeConverter.cs
using System.Globalization;

namespace FlatFlow;

public sealed class DateTimeConverter : ITypeConverter<DateTime>
{
    private readonly string? _format;

    /// <param name="format">
    /// Optional custom format string. When null, uses <see cref="DateTime.Parse"/> with
    /// <see cref="CultureInfo.InvariantCulture"/>.
    /// </param>
    public DateTimeConverter(string? format = null) => _format = format;

    public int MaxFormattedLength => 28; // "o" round-trip format

    public DateTime Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? DateTime.Parse(s, CultureInfo.InvariantCulture)
            : DateTime.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(DateTime value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, _format ?? "O",
            CultureInfo.InvariantCulture);
        return written;
#else
        var s = _format is null
            ? value.ToString("O", CultureInfo.InvariantCulture)
            : value.ToString(_format, CultureInfo.InvariantCulture);
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/DateOnlyConverter.cs
using System.Globalization;

namespace FlatFlow;

#if NET6_0_OR_GREATER
public sealed class DateOnlyConverter : ITypeConverter<DateOnly>
{
    private readonly string? _format;
    public DateOnlyConverter(string? format = null) => _format = format;
    public int MaxFormattedLength => 10; // "yyyy-MM-dd"

    public DateOnly Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? DateOnly.Parse(s, CultureInfo.InvariantCulture)
            : DateOnly.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(DateOnly value, Span<char> destination)
    {
        value.TryFormat(destination, out int written, _format ?? "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        return written;
    }
}
#endif
```

```csharp
// src/FlatFlow/Converters/TimeOnlyConverter.cs
using System.Globalization;

namespace FlatFlow;

#if NET6_0_OR_GREATER
public sealed class TimeOnlyConverter : ITypeConverter<TimeOnly>
{
    private readonly string? _format;
    public TimeOnlyConverter(string? format = null) => _format = format;
    public int MaxFormattedLength => 16; // "HH:mm:ss.fffffff"

    public TimeOnly Parse(ReadOnlySpan<char> span)
    {
        var s = span.ToString();
        return _format is null
            ? TimeOnly.Parse(s, CultureInfo.InvariantCulture)
            : TimeOnly.ParseExact(s, _format, CultureInfo.InvariantCulture);
    }

    public int Format(TimeOnly value, Span<char> destination)
    {
        value.TryFormat(destination, out int written, _format ?? "HH:mm:ss.fffffff",
            CultureInfo.InvariantCulture);
        return written;
    }
}
#endif
```

```csharp
// src/FlatFlow/Converters/GuidConverter.cs
namespace FlatFlow;

public sealed class GuidConverter : ITypeConverter<Guid>
{
    public int MaxFormattedLength => 36; // "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"

    public Guid Parse(ReadOnlySpan<char> span)
    {
#if NET8_0_OR_GREATER
        return Guid.Parse(span);
#else
        return Guid.Parse(span.ToString());
#endif
    }

    public int Format(Guid value, Span<char> destination)
    {
#if NET8_0_OR_GREATER
        value.TryFormat(destination, out int written, "D");
        return written;
#else
        var s = value.ToString("D");
        s.AsSpan().CopyTo(destination);
        return s.Length;
#endif
    }
}
```

```csharp
// src/FlatFlow/Converters/CharConverter.cs
namespace FlatFlow;

public sealed class CharConverter : ITypeConverter<char>
{
    public int MaxFormattedLength => 1;

    public char Parse(ReadOnlySpan<char> span)
    {
        if (span.Length == 1) return span[0];
        throw new FormatException($"Cannot convert '{span.ToString()}' to Char. Expected exactly one character.");
    }

    public int Format(char value, Span<char> destination)
    {
        destination[0] = value;
        return 1;
    }
}
```

```csharp
// src/FlatFlow/Converters/StringConverter.cs
namespace FlatFlow;

public sealed class StringConverter : ITypeConverter<string>
{
    public int MaxFormattedLength => int.MaxValue / 2;

    public string Parse(ReadOnlySpan<char> span) => span.ToString();

    public int Format(string value, Span<char> destination)
    {
        value.AsSpan().CopyTo(destination);
        return value.Length;
    }
}
```

```csharp
// src/FlatFlow/Converters/EnumConverter.cs
namespace FlatFlow;

public sealed class EnumConverter<TEnum> : ITypeConverter<TEnum>
    where TEnum : struct, Enum
{
    public int MaxFormattedLength => 64;

    public TEnum Parse(ReadOnlySpan<char> span)
    {
        if (Enum.TryParse<TEnum>(span.ToString(), ignoreCase: true, out var result))
            return result;
        throw new ArgumentException(
            $"'{span.ToString()}' is not a valid value for {typeof(TEnum).Name}.");
    }

    public int Format(TEnum value, Span<char> destination)
    {
        var name = value.ToString();
        name.AsSpan().CopyTo(destination);
        return name.Length;
    }
}
```

- [ ] **Step 5: Implement `ConverterRegistry`**

```csharp
// src/FlatFlow/Converters/ConverterRegistry.cs
using System.Collections.Concurrent;

namespace FlatFlow;

/// <summary>
/// Maps CLR types to their default <see cref="ITypeConverter{T}"/> instances.
/// All built-in converters are registered at startup. Custom converters override built-ins per field.
/// </summary>
public static class ConverterRegistry
{
    // Converters are stored as object; callers cast to ITypeConverter<T>.
    private static readonly ConcurrentDictionary<Type, object> _converters = new();

    static ConverterRegistry()
    {
        Register<int>(new Int32Converter());
        Register<long>(new Int64Converter());
        Register<decimal>(new DecimalConverter());
        Register<double>(new DoubleConverter());
        Register<float>(new SingleConverter());
        Register<bool>(new BooleanConverter());
        Register<DateTime>(new DateTimeConverter());
        Register<Guid>(new GuidConverter());
        Register<char>(new CharConverter());
        Register<string>(new StringConverter());
#if NET6_0_OR_GREATER
        Register<DateOnly>(new DateOnlyConverter());
        Register<TimeOnly>(new TimeOnlyConverter());
#endif
    }

    public static void Register<T>(ITypeConverter<T> converter) =>
        _converters[typeof(T)] = converter;

    /// <summary>
    /// Returns the registered converter for <typeparamref name="T"/>, or null if none.
    /// </summary>
    public static ITypeConverter<T>? TryGet<T>() =>
        _converters.TryGetValue(typeof(T), out var c) ? (ITypeConverter<T>)c : null;

    /// <summary>
    /// Returns the registered converter for <typeparamref name="T"/>.
    /// Throws <see cref="InvalidOperationException"/> if none is registered.
    /// </summary>
    public static ITypeConverter<T> Get<T>()
    {
        var converter = TryGet<T>();
        if (converter is null)
            throw new InvalidOperationException(
                $"No converter registered for type {typeof(T).FullName}. " +
                $"Call ConverterRegistry.Register<{typeof(T).Name}>(...) or supply a converter via the schema.");
        return converter;
    }

    /// <summary>Returns the converter for <paramref name="type"/> as object, or null.</summary>
    public static object? TryGetUntyped(Type type) =>
        _converters.TryGetValue(type, out var c) ? c : null;
}
```

- [ ] **Step 6: Run tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~Converters" -v m
```

Expected: All converter tests PASS.

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/Converters/ tests/FlatFlow.Tests/Converters/
git commit -m "feat: built-in type converters + ConverterRegistry"
```

---

## Task 4: Schema Model

**Files:**
- Create: `src/FlatFlow/Schema/Alignment.cs`
- Create: `src/FlatFlow/Schema/FieldDescriptor.cs`
- Create: `src/FlatFlow/Schema/SchemaBase.cs`
- Create: `src/FlatFlow/Schema/DelimitedSchema.cs`
- Create: `src/FlatFlow/Schema/FixedLengthSchema.cs`
- Create: `tests/FlatFlow.Tests/Schema/DelimitedSchemaTests.cs`
- Create: `tests/FlatFlow.Tests/Schema/FixedLengthSchemaTests.cs`

- [ ] **Step 1: Write failing schema tests**

```csharp
// tests/FlatFlow.Tests/Schema/DelimitedSchemaTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Schema;

public class DelimitedSchemaTests
{
    [Fact]
    public void Define_MinimalSchema_HasOneField()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .Build();

        Assert.Equal(1, schema.Fields.Count);
        Assert.Equal("Id", schema.Fields[0].Name);
        Assert.Equal(typeof(int), schema.Fields[0].FieldType);
        Assert.Equal(',', schema.Delimiter);
    }

    [Fact]
    public void Define_MultipleFields_IndexesCorrectly()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<DateTime>("CreatedAt")
            .Build();

        Assert.Equal(3, schema.Fields.Count);
        Assert.Equal("Name", schema.Fields[1].Name);
        Assert.Equal(1, schema.Fields[1].Index);
    }

    [Fact]
    public void Define_DuplicateFieldName_Throws()
    {
        var ex = Assert.Throws<FlatFlowException>(() =>
            DelimitedSchema.Define(opts => opts.Delimiter(','))
                .AddField<int>("Id")
                .AddField<string>("Id")
                .Build());

        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Define_HasHeader_SetsFlag()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .Build();

        Assert.True(schema.HasHeader);
    }

    [Fact]
    public void Define_IgnoredField_MarkedIgnored()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .AddIgnoredField()
            .AddField<string>("Name")
            .Build();

        Assert.Equal(3, schema.Fields.Count);
        Assert.True(schema.Fields[1].IsIgnored);
    }

    [Fact]
    public void Define_CustomConverter_StoredOnField()
    {
        var converter = new DateTimeConverter("yyyyMMdd");
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<DateTime>("Date", f => f.UseConverter(converter))
            .Build();

        Assert.Same(converter, schema.Fields[0].Converter);
    }
}
```

```csharp
// tests/FlatFlow.Tests/Schema/FixedLengthSchemaTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Schema;

public class FixedLengthSchemaTests
{
    [Fact]
    public void Define_SingleField_HasCorrectOffset()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id", f => f.Width(10))
            .Build();

        Assert.Equal(1, schema.Fields.Count);
        Assert.Equal(10, schema.Fields[0].Width);
        Assert.Equal(0, schema.Fields[0].Offset);
        Assert.Equal(10, schema.RecordWidth);
    }

    [Fact]
    public void Define_MultipleFields_OffsetsAreContiguous()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id",          f => f.Width(10))
            .AddField<string>("Name",     f => f.Width(30))
            .AddField<DateTime>("Date",   f => f.Width(8))
            .Build();

        Assert.Equal(0,  schema.Fields[0].Offset);
        Assert.Equal(10, schema.Fields[1].Offset);
        Assert.Equal(40, schema.Fields[2].Offset);
        Assert.Equal(48, schema.RecordWidth);
    }

    [Fact]
    public void Define_ZeroWidth_Throws()
    {
        var ex = Assert.Throws<FlatFlowException>(() =>
            FixedLengthSchema.Define()
                .AddField<int>("Id", f => f.Width(0))
                .Build());

        Assert.Contains("width", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Define_AlignmentAndPadding_StoredOnField()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id", f => f.Width(10).AlignRight().Pad('0'))
            .Build();

        Assert.Equal(Alignment.Right, schema.Fields[0].Alignment);
        Assert.Equal('0', schema.Fields[0].PaddingChar);
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~Schema" -v m
```

Expected: Compile error — schema types not defined.

- [ ] **Step 3: Implement `Alignment.cs`**

```csharp
// src/FlatFlow/Schema/Alignment.cs
namespace FlatFlow;

public enum Alignment
{
    Left,
    Right,
}
```

- [ ] **Step 4: Implement `FieldDescriptor.cs`**

```csharp
// src/FlatFlow/Schema/FieldDescriptor.cs
namespace FlatFlow;

/// <summary>
/// Immutable description of one field in a flat file schema.
/// Created by the fluent builders on <see cref="DelimitedSchema"/> and <see cref="FixedLengthSchema"/>.
/// </summary>
public sealed class FieldDescriptor
{
    internal FieldDescriptor(
        int index,
        string name,
        Type fieldType,
        bool isIgnored,
        object? converter,
        // Fixed-length only
        int width = 0,
        int offset = 0,
        Alignment alignment = Alignment.Left,
        char paddingChar = ' ')
    {
        Index = index;
        Name = name;
        FieldType = fieldType;
        IsIgnored = isIgnored;
        Converter = converter;
        Width = width;
        Offset = offset;
        Alignment = alignment;
        PaddingChar = paddingChar;
    }

    /// <summary>0-based field index (column order).</summary>
    public int Index { get; }

    public string Name { get; }
    public Type FieldType { get; }
    public bool IsIgnored { get; }

    /// <summary>
    /// Custom converter as <c>ITypeConverter&lt;T&gt;</c> where T matches <see cref="FieldType"/>.
    /// Null means use the registered default from <see cref="ConverterRegistry"/>.
    /// </summary>
    public object? Converter { get; }

    // Fixed-length only
    public int Width { get; }
    public int Offset { get; }
    public Alignment Alignment { get; }
    public char PaddingChar { get; }
}
```

- [ ] **Step 5: Implement `DelimitedSchema.cs`**

```csharp
// src/FlatFlow/Schema/DelimitedSchema.cs
namespace FlatFlow;

/// <summary>Immutable schema for a delimited flat file (CSV, TSV, etc.).</summary>
public sealed class DelimitedSchema
{
    private DelimitedSchema(
        char delimiter,
        char quoteChar,
        bool hasHeader,
        bool trimWhitespace,
        string? commentPrefix,
        IReadOnlyList<FieldDescriptor> fields)
    {
        Delimiter = delimiter;
        QuoteChar = quoteChar;
        HasHeader = hasHeader;
        TrimWhitespace = trimWhitespace;
        CommentPrefix = commentPrefix;
        Fields = fields;
    }

    public char Delimiter { get; }
    public char QuoteChar { get; }
    public bool HasHeader { get; }
    public bool TrimWhitespace { get; }
    public string? CommentPrefix { get; }
    public IReadOnlyList<FieldDescriptor> Fields { get; }

    /// <summary>Starts building a new delimited schema.</summary>
    public static DelimitedSchemaBuilder Define(Action<DelimitedSchemaOptions> configure)
    {
        var opts = new DelimitedSchemaOptions();
        configure(opts);
        return new DelimitedSchemaBuilder(opts);
    }

    internal static DelimitedSchema FromBuilder(DelimitedSchemaBuilder builder,
        List<FieldDescriptor> fields)
    {
        return new DelimitedSchema(
            builder.Options.DelimiterChar,
            builder.Options.QuoteChar,
            builder.Options.HasHeaderRow,
            builder.Options.TrimWhitespace,
            builder.Options.CommentPrefix,
            fields.AsReadOnly());
    }
}

public sealed class DelimitedSchemaOptions
{
    internal char DelimiterChar { get; private set; } = ',';
    internal char QuoteChar { get; private set; } = '"';
    internal bool HasHeaderRow { get; private set; }
    internal bool TrimWhitespace { get; private set; } = true;
    internal string? CommentPrefix { get; private set; }

    public DelimitedSchemaOptions Delimiter(char c) { DelimiterChar = c; return this; }
    public DelimitedSchemaOptions Quote(char c) { QuoteChar = c; return this; }
    public DelimitedSchemaOptions HasHeader() { HasHeaderRow = true; return this; }
    public DelimitedSchemaOptions NoTrimming() { TrimWhitespace = false; return this; }
    public DelimitedSchemaOptions Comment(string prefix) { CommentPrefix = prefix; return this; }
}

public sealed class DelimitedSchemaBuilder
{
    internal DelimitedSchemaOptions Options { get; }
    private readonly List<FieldDescriptor> _fields = new();
    private int _nextIndex;

    internal DelimitedSchemaBuilder(DelimitedSchemaOptions opts) => Options = opts;

    public DelimitedSchemaBuilder AddField<T>(string name, Action<DelimitedFieldOptions>? configure = null)
    {
        var fieldOpts = new DelimitedFieldOptions();
        configure?.Invoke(fieldOpts);
        _fields.Add(new FieldDescriptor(
            index: _nextIndex++,
            name: name,
            fieldType: typeof(T),
            isIgnored: false,
            converter: fieldOpts.Converter));
        return this;
    }

    public DelimitedSchemaBuilder AddIgnoredField()
    {
        _fields.Add(new FieldDescriptor(
            index: _nextIndex++,
            name: $"__ignored_{_nextIndex}",
            fieldType: typeof(string),
            isIgnored: true,
            converter: null));
        return this;
    }

    public DelimitedSchema Build()
    {
        Validate();
        return DelimitedSchema.FromBuilder(this, _fields);
    }

    private void Validate()
    {
        var names = _fields.Where(f => !f.IsIgnored).Select(f => f.Name).ToList();
        var duplicates = names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
            throw new FlatFlowException(
                $"Schema has duplicate field names: {string.Join(", ", duplicates)}.");
    }
}

public sealed class DelimitedFieldOptions
{
    internal object? Converter { get; private set; }

    public DelimitedFieldOptions UseConverter<T>(ITypeConverter<T> converter)
    {
        Converter = converter;
        return this;
    }
}
```

- [ ] **Step 6: Implement `FixedLengthSchema.cs`**

```csharp
// src/FlatFlow/Schema/FixedLengthSchema.cs
namespace FlatFlow;

/// <summary>Immutable schema for a fixed-length flat file.</summary>
public sealed class FixedLengthSchema
{
    private FixedLengthSchema(IReadOnlyList<FieldDescriptor> fields, int recordWidth)
    {
        Fields = fields;
        RecordWidth = recordWidth;
    }

    public IReadOnlyList<FieldDescriptor> Fields { get; }

    /// <summary>Total expected width of a single record in characters.</summary>
    public int RecordWidth { get; }

    public static FixedLengthSchemaBuilder Define() => new();

    internal static FixedLengthSchema FromBuilder(List<FieldDescriptor> fields, int recordWidth) =>
        new(fields.AsReadOnly(), recordWidth);
}

public sealed class FixedLengthSchemaBuilder
{
    private readonly List<FieldDescriptorDraft> _drafts = new();

    public FixedLengthSchemaBuilder AddField<T>(string name,
        Action<FixedLengthFieldOptions>? configure = null)
    {
        var opts = new FixedLengthFieldOptions();
        configure?.Invoke(opts);
        _drafts.Add(new FieldDescriptorDraft(name, typeof(T), isIgnored: false, opts));
        return this;
    }

    public FixedLengthSchemaBuilder AddIgnoredField(int width)
    {
        var opts = new FixedLengthFieldOptions();
        opts.Width(width);
        _drafts.Add(new FieldDescriptorDraft($"__ignored_{_drafts.Count}", typeof(string),
            isIgnored: true, opts));
        return this;
    }

    public FixedLengthSchema Build()
    {
        Validate();

        var fields = new List<FieldDescriptor>(_drafts.Count);
        int offset = 0;
        int index = 0;
        foreach (var d in _drafts)
        {
            fields.Add(new FieldDescriptor(
                index: index++,
                name: d.Name,
                fieldType: d.FieldType,
                isIgnored: d.IsIgnored,
                converter: d.Options.Converter,
                width: d.Options.FieldWidth,
                offset: offset,
                alignment: d.Options.FieldAlignment,
                paddingChar: d.Options.PaddingCharacter));
            offset += d.Options.FieldWidth;
        }

        return FixedLengthSchema.FromBuilder(fields, offset);
    }

    private void Validate()
    {
        foreach (var d in _drafts)
        {
            if (d.Options.FieldWidth <= 0)
                throw new FlatFlowException(
                    $"Field '{d.Name}' has invalid width {d.Options.FieldWidth}. Width must be > 0.");
        }
    }

    private record FieldDescriptorDraft(
        string Name, Type FieldType, bool IsIgnored, FixedLengthFieldOptions Options);
}

public sealed class FixedLengthFieldOptions
{
    internal int FieldWidth { get; private set; }
    internal Alignment FieldAlignment { get; private set; } = Alignment.Left;
    internal char PaddingCharacter { get; private set; } = ' ';
    internal object? Converter { get; private set; }

    public FixedLengthFieldOptions Width(int width) { FieldWidth = width; return this; }
    public FixedLengthFieldOptions AlignLeft() { FieldAlignment = Alignment.Left; return this; }
    public FixedLengthFieldOptions AlignRight() { FieldAlignment = Alignment.Right; return this; }
    public FixedLengthFieldOptions Pad(char c) { PaddingCharacter = c; return this; }

    public FixedLengthFieldOptions UseConverter<T>(ITypeConverter<T> converter)
    {
        Converter = converter;
        return this;
    }
}
```

- [ ] **Step 7: Run schema tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~Schema" -v m
```

Expected: All schema tests PASS.

- [ ] **Step 8: Commit**

```bash
git add src/FlatFlow/Schema/ tests/FlatFlow.Tests/Schema/
git commit -m "feat: schema model — DelimitedSchema, FixedLengthSchema, FieldDescriptor"
```

---

## Task 5: Delimited Tokenizer

**Files:**
- Create: `src/FlatFlow/Tokenizer/TokenizerState.cs`
- Create: `src/FlatFlow/Tokenizer/RawRecord.cs`
- Create: `src/FlatFlow/Tokenizer/DelimitedTokenizer.cs`
- Create: `tests/FlatFlow.Tests/Tokenizer/DelimitedTokenizerTests.cs`

- [ ] **Step 1: Write failing tokenizer tests**

```csharp
// tests/FlatFlow.Tests/Tokenizer/DelimitedTokenizerTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Tokenizer;

public class DelimitedTokenizerTests
{
    private static RawRecord Tokenize(string line, char delimiter = ',', char quote = '"')
    {
        var buffer = line.ToCharArray();
        var tokenizer = new DelimitedTokenizer(delimiter, quote);
        return tokenizer.Tokenize(buffer.AsSpan());
    }

    [Fact]
    public void Tokenize_SimpleThreeFields_ReturnsThreeSpans()
    {
        var record = Tokenize("alice,30,true");
        Assert.Equal(3, record.FieldCount);
        Assert.Equal("alice", record.GetField(0).ToString());
        Assert.Equal("30",    record.GetField(1).ToString());
        Assert.Equal("true",  record.GetField(2).ToString());
    }

    [Fact]
    public void Tokenize_EmptyField_ReturnsEmptySpan()
    {
        var record = Tokenize("a,,c");
        Assert.Equal(3, record.FieldCount);
        Assert.Equal(string.Empty, record.GetField(1).ToString());
    }

    [Fact]
    public void Tokenize_QuotedField_ReturnsUnquotedContent()
    {
        var record = Tokenize("\"hello world\",2");
        Assert.Equal(2, record.FieldCount);
        Assert.Equal("hello world", record.GetField(0).ToString());
    }

    [Fact]
    public void Tokenize_EscapedQuoteDoubled_ReturnsOneQuote()
    {
        var record = Tokenize("\"say \"\"hi\"\"\",end");
        Assert.Equal("say \"hi\"", record.GetField(0).ToString());
    }

    [Fact]
    public void Tokenize_TabDelimiter_SplitsOnTab()
    {
        var record = Tokenize("a\tb\tc", delimiter: '\t');
        Assert.Equal(3, record.FieldCount);
        Assert.Equal("b", record.GetField(1).ToString());
    }

    [Fact]
    public void Tokenize_SingleField_NoBothDelimiter()
    {
        var record = Tokenize("only");
        Assert.Equal(1, record.FieldCount);
        Assert.Equal("only", record.GetField(0).ToString());
    }

    [Fact]
    public void Tokenize_TrailingDelimiter_LastFieldEmpty()
    {
        var record = Tokenize("a,b,");
        Assert.Equal(3, record.FieldCount);
        Assert.Equal(string.Empty, record.GetField(2).ToString());
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~DelimitedTokenizer" -v m
```

Expected: Compile error — `DelimitedTokenizer`, `RawRecord` not found.

- [ ] **Step 3: Implement `TokenizerState.cs`**

```csharp
// src/FlatFlow/Tokenizer/TokenizerState.cs
namespace FlatFlow;

internal enum TokenizerState
{
    Normal,
    InQuote,
    EscapedQuote,
}
```

- [ ] **Step 4: Implement `RawRecord.cs`**

`RawRecord` stores field boundaries as (start, length) pairs into the original buffer — zero allocation.

```csharp
// src/FlatFlow/Tokenizer/RawRecord.cs
namespace FlatFlow;

/// <summary>
/// Holds the field offsets and lengths for one parsed record.
/// All <see cref="GetField"/> calls return slices of the original buffer — no allocation.
/// </summary>
public ref struct RawRecord
{
    // Stack-allocated storage for up to 64 fields without heap allocation.
    // For records with more fields the builder falls back to a rented array.
    private readonly ReadOnlySpan<char> _buffer;
    private readonly (int Start, int Length)[] _fields;

    internal RawRecord(ReadOnlySpan<char> buffer, (int Start, int Length)[] fields, int fieldCount)
    {
        _buffer = buffer;
        _fields = fields;
        FieldCount = fieldCount;
    }

    public int FieldCount { get; }

    public ReadOnlySpan<char> GetField(int index)
    {
        if ((uint)index >= (uint)FieldCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        var (start, length) = _fields[index];
        return _buffer.Slice(start, length);
    }
}
```

- [ ] **Step 5: Implement `DelimitedTokenizer.cs`**

```csharp
// src/FlatFlow/Tokenizer/DelimitedTokenizer.cs
using System.Buffers;

namespace FlatFlow;

/// <summary>
/// Stateless, allocation-free parser for a single delimited line.
/// Operates on a <see cref="ReadOnlySpan{T}"/> of the caller's buffer.
/// </summary>
public sealed class DelimitedTokenizer
{
    private readonly char _delimiter;
    private readonly char _quote;

    public DelimitedTokenizer(char delimiter, char quote = '"')
    {
        _delimiter = delimiter;
        _quote = quote;
    }

    /// <summary>
    /// Parses one line into a <see cref="RawRecord"/>.
    /// Quoted fields that contain escaped quotes (<c>""</c>) are unescaped in-place
    /// into a temporary rented buffer — only that field incurs an allocation when
    /// escaped quotes are present.
    /// </summary>
    public RawRecord Tokenize(ReadOnlySpan<char> line)
    {
        // Rent a working buffer for unescaped content and field index storage.
        // Both live in rented arrays so the span can escape this method as RawRecord.
        char[] unescapedBuf = ArrayPool<char>.Shared.Rent(line.Length);
        (int Start, int Length)[] fieldIndex = ArrayPool<(int, int)>.Shared.Rent(64);

        try
        {
            int writePos = 0;    // position in unescapedBuf
            int fieldCount = 0;
            int fieldStart = 0;  // start of current field in unescapedBuf

            var state = TokenizerState.Normal;
            int i = 0;

            while (i < line.Length)
            {
                char c = line[i];

                switch (state)
                {
                    case TokenizerState.Normal:
                        if (c == _quote)
                        {
                            // Opening quote — field starts after this char.
                            fieldStart = writePos;
                            state = TokenizerState.InQuote;
                        }
                        else if (c == _delimiter)
                        {
                            // End of unquoted field.
                            if (fieldCount >= fieldIndex.Length)
                                GrowFieldIndex(ref fieldIndex, fieldCount);
                            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);
                            fieldStart = writePos;
                        }
                        else
                        {
                            unescapedBuf[writePos++] = c;
                        }
                        break;

                    case TokenizerState.InQuote:
                        if (c == _quote)
                            state = TokenizerState.EscapedQuote;
                        else
                            unescapedBuf[writePos++] = c;
                        break;

                    case TokenizerState.EscapedQuote:
                        if (c == _quote)
                        {
                            // Doubled quote inside quoted field → literal quote.
                            unescapedBuf[writePos++] = _quote;
                            state = TokenizerState.InQuote;
                        }
                        else if (c == _delimiter)
                        {
                            // Closing quote followed by delimiter.
                            if (fieldCount >= fieldIndex.Length)
                                GrowFieldIndex(ref fieldIndex, fieldCount);
                            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);
                            fieldStart = writePos;
                            state = TokenizerState.Normal;
                        }
                        else
                        {
                            // Closing quote followed by non-delimiter — treat as literal.
                            unescapedBuf[writePos++] = c;
                            state = TokenizerState.Normal;
                        }
                        break;
                }
                i++;
            }

            // Commit the last field.
            if (fieldCount >= fieldIndex.Length)
                GrowFieldIndex(ref fieldIndex, fieldCount);
            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);

            // Copy field index into a right-sized array that the RawRecord owns.
            var ownedIndex = new (int, int)[fieldCount];
            Array.Copy(fieldIndex, ownedIndex, fieldCount);

            // Copy the unescaped content into a right-sized buffer.
            var ownedBuf = new char[writePos];
            Array.Copy(unescapedBuf, ownedBuf, writePos);

            return new RawRecord(ownedBuf.AsSpan(), ownedIndex, fieldCount);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(unescapedBuf);
            ArrayPool<(int, int)>.Shared.Return(fieldIndex);
        }
    }

    private static void GrowFieldIndex(ref (int, int)[] fieldIndex, int currentCount)
    {
        var larger = ArrayPool<(int, int)>.Shared.Rent(currentCount * 2);
        Array.Copy(fieldIndex, larger, currentCount);
        ArrayPool<(int, int)>.Shared.Return(fieldIndex);
        fieldIndex = larger;
    }
}
```

> **Note on allocation:** The `RawRecord` returned here owns small `char[]` arrays for the unescaped buffer and field index. The true zero-allocation path in `RawFlatReader` (Task 7) reuses a single persistent buffer across records and avoids this copy — the tokenizer test helper above uses the simple path for test clarity.

- [ ] **Step 6: Run tokenizer tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~DelimitedTokenizer" -v m
```

Expected: All 7 tokenizer tests PASS.

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/Tokenizer/ tests/FlatFlow.Tests/Tokenizer/DelimitedTokenizerTests.cs
git commit -m "feat: DelimitedTokenizer — state-machine span-based delimited parser"
```

---

## Task 6: Fixed-Length Tokenizer

**Files:**
- Create: `src/FlatFlow/Tokenizer/FixedLengthTokenizer.cs`
- Create: `tests/FlatFlow.Tests/Tokenizer/FixedLengthTokenizerTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// tests/FlatFlow.Tests/Tokenizer/FixedLengthTokenizerTests.cs
using FlatFlow;

namespace FlatFlow.Tests.Tokenizer;

public class FixedLengthTokenizerTests
{
    private static FixedLengthSchema TwoFieldSchema() =>
        FixedLengthSchema.Define()
            .AddField<int>("Id",     f => f.Width(5).AlignRight().Pad('0'))
            .AddField<string>("Name",f => f.Width(10).AlignLeft())
            .Build();

    [Fact]
    public void Tokenize_ExactWidth_ReturnsFields()
    {
        var schema = TwoFieldSchema();
        var tokenizer = new FixedLengthTokenizer(schema);
        var line = "00042Alice     ".AsSpan();

        var record = tokenizer.Tokenize(line);
        Assert.Equal(2, record.FieldCount);
        Assert.Equal("00042",      record.GetField(0).ToString());
        Assert.Equal("Alice     ", record.GetField(1).ToString());
    }

    [Fact]
    public void Tokenize_LineShorterThanRecordWidth_Throws()
    {
        var schema = TwoFieldSchema(); // expects 15 chars
        var tokenizer = new FixedLengthTokenizer(schema);
        var ex = Assert.Throws<FlatFlowException>(() => tokenizer.Tokenize("00042".AsSpan()));
        Assert.Contains("width", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StripPadding_LeftAligned_TrimsTrailingSpaces()
    {
        var raw = "Alice     ".AsSpan();
        var stripped = FixedLengthTokenizer.StripPadding(raw, Alignment.Left, ' ');
        Assert.Equal("Alice", stripped.ToString());
    }

    [Fact]
    public void StripPadding_RightAligned_TrimsLeadingZeros()
    {
        var raw = "00042".AsSpan();
        var stripped = FixedLengthTokenizer.StripPadding(raw, Alignment.Right, '0');
        Assert.Equal("42", stripped.ToString());
    }

    [Fact]
    public void StripPadding_AllPadding_ReturnsEmptySpan()
    {
        var raw = "     ".AsSpan();
        var stripped = FixedLengthTokenizer.StripPadding(raw, Alignment.Left, ' ');
        Assert.Equal(string.Empty, stripped.ToString());
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~FixedLengthTokenizer" -v m
```

Expected: Compile error.

- [ ] **Step 3: Implement `FixedLengthTokenizer.cs`**

```csharp
// src/FlatFlow/Tokenizer/FixedLengthTokenizer.cs
namespace FlatFlow;

/// <summary>
/// Splits a fixed-length line into field spans using offset + width from <see cref="FixedLengthSchema"/>.
/// All returned spans are slices of the caller's buffer — zero allocation.
/// </summary>
public sealed class FixedLengthTokenizer
{
    private readonly FixedLengthSchema _schema;

    public FixedLengthTokenizer(FixedLengthSchema schema) => _schema = schema;

    /// <summary>
    /// Slices <paramref name="line"/> into a <see cref="RawRecord"/> using schema offsets.
    /// The returned record borrows from the caller's buffer — do not mutate the buffer
    /// while the record is in use.
    /// </summary>
    public RawRecord Tokenize(ReadOnlySpan<char> line)
    {
        if (line.Length < _schema.RecordWidth)
            throw new FlatFlowException(
                $"Line is {line.Length} characters wide but schema expects {_schema.RecordWidth}. " +
                $"Ensure the record width matches the schema.");

        var fields = _schema.Fields;
        var index = new (int Start, int Length)[fields.Count];

        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            index[i] = (field.Offset, field.Width);
        }

        // RawRecord borrows the span — caller must keep the buffer alive.
        return new RawRecord(line, index, fields.Count);
    }

    /// <summary>
    /// Strips padding from a fixed-length field span without allocation.
    /// </summary>
    public static ReadOnlySpan<char> StripPadding(
        ReadOnlySpan<char> span, Alignment alignment, char paddingChar)
    {
        return alignment == Alignment.Left
            ? span.TrimEnd(paddingChar)
            : span.TrimStart(paddingChar);
    }
}
```

- [ ] **Step 4: Run tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~FixedLengthTokenizer" -v m
```

Expected: All 5 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/Tokenizer/FixedLengthTokenizer.cs tests/FlatFlow.Tests/Tokenizer/FixedLengthTokenizerTests.cs
git commit -m "feat: FixedLengthTokenizer — zero-alloc slice-based fixed-length parser"
```

---

## Task 7: Options Types

**Files:**
- Create: `src/FlatFlow/Raw/NewLineStyle.cs`
- Create: `src/FlatFlow/Raw/TruncationPolicy.cs`
- Create: `src/FlatFlow/Raw/ReaderOptions.cs`
- Create: `src/FlatFlow/Raw/WriterOptions.cs`

No tests — pure data classes; tested implicitly by reader/writer tests.

- [ ] **Step 1: Create options types**

```csharp
// src/FlatFlow/Raw/NewLineStyle.cs
namespace FlatFlow;

public enum NewLineStyle
{
    Environment,
    CrLf,
    Lf,
    Cr,
}
```

```csharp
// src/FlatFlow/Raw/TruncationPolicy.cs
namespace FlatFlow;

public enum TruncationPolicy
{
    /// <summary>Throw a <see cref="FlatFlowException"/> if a value is too long for its field.</summary>
    Throw,

    /// <summary>Silently truncate the value to fit the field width.</summary>
    Silent,
}
```

```csharp
// src/FlatFlow/Raw/ReaderOptions.cs
using System.Text;

namespace FlatFlow;

public sealed class ReaderOptions
{
    public static readonly ReaderOptions Default = new();

    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public bool DetectBom { get; init; } = true;
    public string? CommentPrefix { get; init; }

    /// <summary>
    /// Called on each record-level error. Return <see cref="ErrorAction.Throw"/> (default),
    /// <see cref="ErrorAction.Skip"/>, or <see cref="ErrorAction.Collect"/>.
    /// Null means <see cref="ErrorAction.Throw"/>.
    /// </summary>
    public Func<FlatFlowError, ErrorAction>? OnError { get; init; }

    public int BufferSize { get; init; } = 4096;
}
```

```csharp
// src/FlatFlow/Raw/WriterOptions.cs
using System.Text;

namespace FlatFlow;

public sealed class WriterOptions
{
    public static readonly WriterOptions Default = new();

    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public NewLineStyle NewLine { get; init; } = NewLineStyle.Environment;
    public TruncationPolicy FieldTruncation { get; init; } = TruncationPolicy.Throw;
}
```

- [ ] **Step 2: Build**

```bash
dotnet build src/FlatFlow/FlatFlow.csproj
```

Expected: `Build succeeded.`

- [ ] **Step 3: Commit**

```bash
git add src/FlatFlow/Raw/NewLineStyle.cs src/FlatFlow/Raw/TruncationPolicy.cs \
        src/FlatFlow/Raw/ReaderOptions.cs src/FlatFlow/Raw/WriterOptions.cs
git commit -m "feat: ReaderOptions, WriterOptions, NewLineStyle, TruncationPolicy"
```

---

## Task 8: RawFlatReader

**Files:**
- Create: `src/FlatFlow/Raw/RawFlatReader.cs`
- Create: `tests/FlatFlow.Tests/Raw/RawFlatReaderTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// tests/FlatFlow.Tests/Raw/RawFlatReaderTests.cs
using FlatFlow;
using System.Text;

namespace FlatFlow.Tests.Raw;

public class RawFlatReaderTests
{
    private static Stream ToStream(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    private static DelimitedSchema CsvSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

    [Fact]
    public void Read_TwoRecords_YieldsBothRawRecords()
    {
        using var reader = new RawFlatReader(ToStream("1,Alice\n2,Bob\n"), CsvSchema());
        var records = reader.Read().ToList();

        Assert.Equal(2, records.Count);
        Assert.Equal("1",     records[0].GetField(0).ToString());
        Assert.Equal("Alice", records[0].GetField(1).ToString());
        Assert.Equal("2",     records[1].GetField(0).ToString());
        Assert.Equal("Bob",   records[1].GetField(1).ToString());
    }

    [Fact]
    public void Read_EmptyStream_YieldsNoRecords()
    {
        using var reader = new RawFlatReader(ToStream(string.Empty), CsvSchema());
        Assert.Empty(reader.Read());
    }

    [Fact]
    public void Read_SkipsCommentLines()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

        var opts = new ReaderOptions { CommentPrefix = "#" };
        using var reader = new RawFlatReader(ToStream("# comment\n1,Alice\n"), schema, opts);
        var records = reader.Read().ToList();
        Assert.Equal(1, records.Count);
        Assert.Equal("Alice", records[0].GetField(1).ToString());
    }

    [Fact]
    public void Read_SkipsHeaderRow_WhenHasHeaderTrue()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

        using var reader = new RawFlatReader(ToStream("Id,Name\n1,Alice\n"), schema);
        var records = reader.Read().ToList();
        Assert.Equal(1, records.Count);
        Assert.Equal("1", records[0].GetField(0).ToString());
    }

    [Fact]
    public void Read_FixedLength_YieldsCorrectSlices()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id",      f => f.Width(5).AlignRight().Pad('0'))
            .AddField<string>("Name", f => f.Width(10).AlignLeft())
            .Build();

        using var reader = new RawFlatReader(ToStream("00001Alice     \n00002Bob       \n"), schema);
        var records = reader.Read().ToList();
        Assert.Equal(2, records.Count);
        Assert.Equal("00001",      records[0].GetField(0).ToString());
        Assert.Equal("Bob       ", records[1].GetField(1).ToString());
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~RawFlatReader" -v m
```

Expected: Compile error.

- [ ] **Step 3: Implement `RawFlatReader.cs`**

```csharp
// src/FlatFlow/Raw/RawFlatReader.cs
using System.Buffers;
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
    private readonly object _schema;       // DelimitedSchema | FixedLengthSchema
    private readonly ReaderOptions _opts;
    private readonly DelimitedTokenizer? _delimitedTokenizer;
    private readonly FixedLengthTokenizer? _fixedTokenizer;
    private readonly List<FlatFlowError> _errors = new();
    private bool _disposed;

    public RawFlatReader(Stream stream, DelimitedSchema schema,
        ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _reader = new StreamReader(stream, _opts.Encoding, _opts.DetectBom,
            _opts.BufferSize, leaveOpen: false);
        _schema = schema;
        _delimitedTokenizer = new DelimitedTokenizer(schema.Delimiter, schema.QuoteChar);
    }

    public RawFlatReader(Stream stream, FixedLengthSchema schema,
        ReaderOptions? options = null)
    {
        _opts = options ?? ReaderOptions.Default;
        _reader = new StreamReader(stream, _opts.Encoding, _opts.DetectBom,
            _opts.BufferSize, leaveOpen: false);
        _schema = schema;
        _fixedTokenizer = new FixedLengthTokenizer(schema);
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

            // Skip blank lines.
            if (line.Length == 0) continue;

            // Skip comment lines.
            var commentPrefix = _opts.CommentPrefix
                ?? (_schema is DelimitedSchema ds ? ds.CommentPrefix : null);
            if (commentPrefix is not null && line.StartsWith(commentPrefix,
                StringComparison.Ordinal))
                continue;

            // Skip header row.
            if (!headerSkipped && _schema is DelimitedSchema dschema && dschema.HasHeader)
            {
                headerSkipped = true;
                continue;
            }

            RawRecord record;
            try
            {
                if (_delimitedTokenizer is not null)
                    record = _delimitedTokenizer.Tokenize(line.AsSpan());
                else
                    record = _fixedTokenizer!.Tokenize(line.AsSpan());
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
                switch (action)
                {
                    case ErrorAction.Throw:
                        throw new FlatFlowException(error);
                    case ErrorAction.Skip:
                        continue;
                    case ErrorAction.Collect:
                        _errors.Add(error);
                        continue;
                }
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
```

- [ ] **Step 4: Run tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~RawFlatReader" -v m
```

Expected: All tests PASS.

- [ ] **Step 5: Commit**

```bash
git add src/FlatFlow/Raw/RawFlatReader.cs tests/FlatFlow.Tests/Raw/RawFlatReaderTests.cs
git commit -m "feat: RawFlatReader — span-based raw record iteration for delimited + fixed-length"
```

---

## Task 9: RawFlatWriter

**Files:**
- Create: `src/FlatFlow/Raw/RawFlatWriter.cs`
- Create: `tests/FlatFlow.Tests/Raw/RawFlatWriterTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// tests/FlatFlow.Tests/Raw/RawFlatWriterTests.cs
using FlatFlow;
using System.Text;

namespace FlatFlow.Tests.Raw;

public class RawFlatWriterTests
{
    [Fact]
    public void Write_TwoDelimitedRecords_ProducesCorrectOutput()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

        using var ms = new MemoryStream();
        using var writer = new RawFlatWriter(ms, schema);

        writer.WriteRecord(new[] { "1".AsSpan(), "Alice".AsSpan() });
        writer.WriteRecord(new[] { "2".AsSpan(), "Bob".AsSpan() });
        writer.Flush();

        var result = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Equal($"1,Alice{Environment.NewLine}2,Bob{Environment.NewLine}", result);
    }

    [Fact]
    public void Write_FieldContainingDelimiter_QuotesField()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<string>("Name")
            .Build();

        using var ms = new MemoryStream();
        using var writer = new RawFlatWriter(ms, schema);
        writer.WriteRecord(new[] { "Smith, Jr".AsSpan() });
        writer.Flush();

        var result = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("\"Smith, Jr\"", result);
    }

    [Fact]
    public void Write_FixedLength_PadsAndAlignsCorrectly()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id",      f => f.Width(5).AlignRight().Pad('0'))
            .AddField<string>("Name", f => f.Width(10).AlignLeft())
            .Build();

        using var ms = new MemoryStream();
        using var writer = new RawFlatWriter(ms, schema);
        writer.WriteRecord(new[] { "42".AsSpan(), "Alice".AsSpan() });
        writer.Flush();

        var result = Encoding.UTF8.GetString(ms.ToArray());
        Assert.StartsWith("00042Alice     ", result);
    }

    [Fact]
    public void Write_FixedLength_ValueTooLong_Throws()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<string>("Name", f => f.Width(3))
            .Build();

        using var ms = new MemoryStream();
        using var writer = new RawFlatWriter(ms, schema,
            new WriterOptions { FieldTruncation = TruncationPolicy.Throw });
        var ex = Assert.Throws<FlatFlowException>(
            () => writer.WriteRecord(new[] { "TooLong".AsSpan() }));
        Assert.Contains("truncat", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
```

- [ ] **Step 2: Run tests — verify they fail**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~RawFlatWriter" -v m
```

Expected: Compile error.

- [ ] **Step 3: Implement `RawFlatWriter.cs`**

```csharp
// src/FlatFlow/Raw/RawFlatWriter.cs
using System.Buffers;
using System.Text;

namespace FlatFlow;

/// <summary>
/// Writes raw field spans to a flat file, applying delimiter insertion (delimited)
/// or padding/alignment (fixed-length).
/// </summary>
public sealed class RawFlatWriter : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly object _schema;
    private readonly WriterOptions _opts;
    private bool _disposed;

    public RawFlatWriter(Stream stream, DelimitedSchema schema, WriterOptions? options = null)
    {
        _opts = options ?? WriterOptions.Default;
        _schema = schema;
        _writer = new StreamWriter(stream, _opts.Encoding, leaveOpen: false);
        _writer.NewLine = ResolveNewLine(_opts.NewLine);
    }

    public RawFlatWriter(Stream stream, FixedLengthSchema schema, WriterOptions? options = null)
    {
        _opts = options ?? WriterOptions.Default;
        _schema = schema;
        _writer = new StreamWriter(stream, _opts.Encoding, leaveOpen: false);
        _writer.NewLine = ResolveNewLine(_opts.NewLine);
    }

    /// <summary>
    /// Writes one record. <paramref name="fields"/> must have the same count
    /// as the schema's non-ignored fields, in order.
    /// </summary>
    public void WriteRecord(ReadOnlySpan<ReadOnlySpan<char>> fields)
    {
        if (_schema is DelimitedSchema ds)
            WriteDelimited(fields, ds);
        else
            WriteFixed(fields, (FixedLengthSchema)_schema);

        _writer.WriteLine();
    }

    private void WriteDelimited(ReadOnlySpan<ReadOnlySpan<char>> fields, DelimitedSchema schema)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) _writer.Write(schema.Delimiter);
            var field = fields[i];
            bool needsQuoting = field.Contains(schema.Delimiter) ||
                                field.Contains(schema.QuoteChar) ||
                                field.Contains('\n') ||
                                field.Contains('\r');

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

    private void WriteFixed(ReadOnlySpan<ReadOnlySpan<char>> fields, FixedLengthSchema schema)
    {
        var nonIgnored = schema.Fields.Where(f => !f.IsIgnored).ToList();
        for (int i = 0; i < nonIgnored.Count; i++)
        {
            var field = nonIgnored[i];
            var value = i < fields.Length ? fields[i] : ReadOnlySpan<char>.Empty;

            if (value.Length > field.Width)
            {
                if (_opts.FieldTruncation == TruncationPolicy.Throw)
                    throw new FlatFlowException(
                        $"Field '{field.Name}' value is {value.Length} chars but width is {field.Width}. " +
                        $"Set WriterOptions.FieldTruncation = Silent to truncate silently.");
                value = value[..field.Width];
            }

            int padding = field.Width - value.Length;
            if (field.Alignment == Alignment.Right)
            {
                for (int p = 0; p < padding; p++) _writer.Write(field.PaddingChar);
                _writer.Write(value);
            }
            else
            {
                _writer.Write(value);
                for (int p = 0; p < padding; p++) _writer.Write(field.PaddingChar);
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
```

- [ ] **Step 4: Fix `WriteRecord` signature — `ReadOnlySpan<ReadOnlySpan<char>>` is not directly passable from callers using arrays**

Add a convenience overload:

```csharp
// Add inside RawFlatWriter class, below the existing WriteRecord method:

/// <summary>Convenience overload accepting an array of spans.</summary>
public void WriteRecord(ReadOnlySpan<char>[] fields) =>
    WriteRecord(new ReadOnlySpan<ReadOnlySpan<char>>(fields));
```

- [ ] **Step 5: Run tests — verify they pass**

```bash
dotnet test tests/FlatFlow.Tests/FlatFlow.Tests.csproj --filter "FullyQualifiedName~RawFlatWriter" -v m
```

Expected: All tests PASS.

- [ ] **Step 6: Run full test suite**

```bash
dotnet test FlatFlow.sln -v m
```

Expected: All tests PASS.

- [ ] **Step 7: Commit**

```bash
git add src/FlatFlow/Raw/RawFlatWriter.cs tests/FlatFlow.Tests/Raw/RawFlatWriterTests.cs
git commit -m "feat: RawFlatWriter — delimited quoting + fixed-length padding/alignment"
```

---

## Self-Review

**Spec coverage check:**

| Spec requirement | Covered? |
|---|---|
| Target frameworks: netstandard2.1, net8.0 | ✅ Task 1 — multi-targeting in csproj |
| Package structure: FlatFlow, FlatFlow.Attributes | ✅ Task 1 — stubs created |
| Layer 1: DelimitedTokenizer — state machine, span-based | ✅ Task 5 |
| Layer 1: FixedLengthTokenizer — slice-based, zero alloc | ✅ Task 6 |
| Layer 1: RawFlatReader / RawFlatWriter | ✅ Tasks 8–9 |
| Layer 2: Schema immutable, thread-safe, validated | ✅ Task 4 |
| Layer 2: FieldDescriptor | ✅ Task 4 |
| Layer 2: ITypeConverter\<T\> | ✅ Task 2 |
| Built-in converters: int, long, decimal, double, float, bool, DateTime, DateOnly, TimeOnly, Guid, string, char, enum | ✅ Task 3 |
| net8.0+ span-native parse overloads | ✅ Task 3 — `#if NET8_0_OR_GREATER` |
| ErrorAction: Throw / Skip / Collect | ✅ Tasks 2, 8 |
| FlatFlowError with all specified fields | ✅ Task 2 |
| FlatFlowResult\<T\> discriminated union | ✅ Task 2 (used by Plan 2's Layer 3) |
| ReaderOptions / WriterOptions | ✅ Task 7 |
| Delimited: custom delimiter, quote char, header, comments, trimming | ✅ Tasks 4, 5, 8 |
| Delimited: RFC 4180 quoting, doubled quotes | ✅ Task 5 |
| Fixed-length: padding, alignment, truncation policy | ✅ Tasks 4, 6, 9 |
| ConverterRegistry | ✅ Task 3 |
| Unit test project wired up | ✅ Task 1 |

**Not in this plan (intentionally deferred):**
- Layer 3 (FlatReader\<T\>, FlatWriter\<T\>) → Plan 2
- FlatFlow.Attributes + attribute-based schemas → Plan 3
- Source generators → Plan 4
- Hierarchical reader/writer → Plan 5
- FlatFlow.Pipelines → Plan 6
- BenchmarkDotNet project → Plan 6
- Integration test project → Plan 6
- Multiline fields (newline inside quotes) → Plan 2 (requires RawFlatReader to buffer across lines)
- `net8.0` SearchValues\<char\> fast scanning → Plan 6 optimisation pass
