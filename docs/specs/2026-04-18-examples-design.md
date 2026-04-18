# FlatFlow Examples — Design Specification

**Date:** 2026-04-18
**Status:** Approved

---

## Overview

Add an `examples/` directory containing 11 numbered, self-contained console app projects that demonstrate each key usage pattern of the FlatFlow library. The primary audience is library consumers learning the API.

---

## Goals

- Each example is a runnable `dotnet run` project — no setup beyond cloning the repo
- Examples follow a natural learning progression (numbered 01–11)
- Each project is fully self-contained and copy-pasteable by a consumer
- Sample data files are embedded alongside the code

---

## Directory Structure

```
examples/
  01-delimited-read/
    FlatFlow.Examples.DelimitedRead.csproj
    Program.cs
    data/orders.csv
  02-delimited-write/
    FlatFlow.Examples.DelimitedWrite.csproj
    Program.cs
  03-fixed-length-read/
    FlatFlow.Examples.FixedLengthRead.csproj
    Program.cs
    data/transactions.txt
  04-fixed-length-write/
    FlatFlow.Examples.FixedLengthWrite.csproj
    Program.cs
  05-fluent-schema/
    FlatFlow.Examples.FluentSchema.csproj
    Program.cs
    data/products.csv
  06-raw-reader/
    FlatFlow.Examples.RawReader.csproj
    Program.cs
    data/raw.csv
  07-error-handling/
    FlatFlow.Examples.ErrorHandling.csproj
    Program.cs
    data/bad-orders.csv
  08-source-generated/
    FlatFlow.Examples.SourceGenerated.csproj
    Program.cs
    data/orders.csv
  09-pipelines/
    FlatFlow.Examples.Pipelines.csproj
    Program.cs
    data/orders.csv
  10-hierarchical/
    FlatFlow.Examples.Hierarchical.csproj
    Program.cs
    data/file.txt
  11-cnab240/
    FlatFlow.Examples.Cnab240.csproj
    Program.cs
    data/sample.rem
```

---

## Per-Project Conventions

- **Target framework:** `net10.0` for all projects including `09-pipelines` (`FlatFlow.Pipelines` targets `net8.0`+ so `net10.0` is compatible)
- **References:** `ProjectReference` to the relevant `src/` projects — no NuGet packages, examples live in the same repo
- **Entry point:** Top-level statements in `Program.cs` — no boilerplate class/namespace
- **Header comment:** Short comment block at the top of each `Program.cs` describing what the example demonstrates
- **Output:** Each example prints readable output to `Console` showing what happened
- **Sample data:** Embedded as `<Content>` with `CopyToOutputDirectory = Always`
- **No shared project:** Each example is fully independent

**Running an example:**
```bash
dotnet run --project examples/01-delimited-read
```

---

## Solution Integration

All 11 projects are added to `FlatFlow.slnx` under a new `/examples/` solution folder, alongside the existing `/src/`, `/tests/`, and `/benchmarks/` folders.

`Directory.Build.props` settings (`Nullable`, `ImplicitUsings`, `LangVersion`, `TreatWarningsAsErrors`) apply globally — no overrides needed in example projects.

If the repo uses Central Package Management (`Directory.Packages.props`), example projects inherit versions from there.

---

## Example Catalogue

### 01 — delimited-read
**Key API:** `FlatReader<T>` + `[DelimitedRecord]`  
**Demonstrates:** Attribute schema, `[HasHeader]`, sync `Read()` loop over an `Order` CSV file.

### 02 — delimited-write
**Key API:** `FlatWriter<T>` + `[DelimitedRecord]`  
**Demonstrates:** Writing a list of objects to a CSV stream, configuring `WriterOptions` newline style.

### 03 — fixed-length-read
**Key API:** `FlatReader<T>` + `[FixedLengthRecord]`  
**Demonstrates:** Width, alignment, and padding attributes on a `Transaction` model, sync read loop.

### 04 — fixed-length-write
**Key API:** `FlatWriter<T>` + `[FixedLengthRecord]`  
**Demonstrates:** Padding, alignment, and `TruncationPolicy` on write.

### 05 — fluent-schema
**Key API:** `DelimitedSchema.Define()` / `FixedLengthSchema.Define()`  
**Demonstrates:** Defining schemas programmatically without attributes — same record type mapped two ways. Useful when the type cannot be annotated (third-party types, DTOs).

### 06 — raw-reader
**Key API:** `RawFlatReader`  
**Demonstrates:** Span-based zero-allocation field access, manual parsing of `ReadOnlySpan<char>` fields without producing typed objects.

### 07 — error-handling
**Key API:** `ReaderOptions.OnError`, `ErrorAction`, `ReadResults()`  
**Demonstrates:** Three error strategies side by side on a CSV with intentionally bad rows:
1. Default — throw on first error
2. Collect — read all records, inspect `reader.Errors` after
3. Result stream — `ReadResults()` yielding both successes and failures in one loop

### 08 — source-generated
**Key API:** `[GenerateFlatReader]` / `[GenerateFlatWriter]`  
**Demonstrates:** Opting into the source generator path, using the generated `OrderFlatReader` / `OrderFlatWriter`, same output as the reflection path but AOT-safe and zero-reflection.

### 09 — pipelines
**Key API:** `PipelineFlatReader<T>` / `PipelineFlatWriter<T>`  
**Demonstrates:** Wiring `PipeReader`/`PipeWriter` from `System.IO.Pipelines`, async `ReadResultsAsync`, suitable for high-throughput server scenarios. Targets `net8.0`.

### 10 — hierarchical
**Key API:** `HierarchicalFlatReader` / `HierarchicalFlatWriter`  
**Demonstrates:**
- Defining a `FileLayout` with file header, groups (batch header + details + batch trailer), and file trailer
- Cardinality rules: `.Required()`, `.Optional()`, `.Many()`
- Aggregated read (`reader.Read()` → `FileResult`)
- Streaming read (`reader.ReadFlattened()` → switch on `FlatEntry<T>`)
- Writing a hierarchical file with `HierarchicalFlatWriter`
- Audit mode (`LayoutOptions.AuditMode`) with error report

### 11 — cnab240
**Key API:** `HierarchicalFlatWriter` + `HierarchicalFlatReader`  
**Demonstrates:** A real-world CNAB 240 fixed-length banking file — write then read back as a round-trip.

**Record types included:**

| Record type byte (pos 7) | Name | Description |
|---|---|---|
| `0` | `Cnab240FileHeader` | File header — one per file |
| `1` | `Cnab240LoteHeader` | Lot (batch) header |
| `3` + segment `A` | `Cnab240SegmentA` | Credit transfer detail |
| `5` | `Cnab240LoteTrailer` | Lot trailer with record count |
| `9` | `Cnab240FileTrailer` | File trailer with lot count |

**Field widths** follow the official CNAB 240 specification (240 characters per record, fixed-length).

**`IdentifiedBy` predicates** inspect the raw line's record type byte (position 7) and, for segment records, the segment code byte (position 13).

**Layout structure:**
```
FileHeader (required, one)
  Group (one or more)
    LoteHeader (required, one)
    SegmentA   (required, one or more)
    LoteTrailer (required, one)
FileTrailer (required, one)
```

The example writes a file with two lots and several SegmentA records each, then reads it back using aggregated `reader.Read()` and prints each record to the console to confirm round-trip fidelity.

---

## What Is Not Included

- No shared helper library between examples — each is fully self-contained
- No NUnit/xUnit tests inside example projects — examples are demonstrative, not assertions
- No async variants in `01–06` to keep early examples simple; async is introduced in `09-pipelines`
- CNAB 240 covers only the mandatory record types (FileHeader, LoteHeader, SegmentA, LoteTrailer, FileTrailer) — optional segments (B, J, O, etc.) are out of scope
