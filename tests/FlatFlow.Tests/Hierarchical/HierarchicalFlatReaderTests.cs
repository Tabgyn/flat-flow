using System.Text;
using FlatFlow;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

namespace FlatFlow.Tests.Hierarchical;

public class HierarchicalFlatReaderTests
{
    private static Stream Lines(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    [DelimitedRecord(',')]
    private sealed class FileHeader
    {
        [Field(1)] public string TypeCode { get; set; } = "";
        [Field(2)] public string Code { get; set; } = "";
    }

    [DelimitedRecord(',')]
    private sealed class BatchHeader
    {
        [Field(1)] public string TypeCode { get; set; } = "";
        [Field(2)] public string Code { get; set; } = "";
    }

    [DelimitedRecord(',')]
    private sealed class Detail
    {
        [Field(1)] public string TypeCode { get; set; } = "";
        [Field(2)] public int Amount { get; set; }
    }

    [DelimitedRecord(',')]
    private sealed class FileTrailer
    {
        [Field(1)] public string TypeCode { get; set; } = "";
        [Field(2)] public string Code { get; set; } = "";
    }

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
        Assert.Single(result.Groups[1].GetMany<Detail>());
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
        Assert.Equal(1L, entries[0].LineNumber);
        Assert.Equal(2L, entries[1].LineNumber);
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
                w.Write(new FileHeader { TypeCode = "H", Code = "header" });
                w.Write(new Detail { TypeCode = "D", Amount = 42 });
                w.Write(new FileTrailer { TypeCode = "T", Code = "trailer" });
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
        Assert.Equal(lineNums.OrderBy(n => n).ToList(), lineNums);
    }
}
