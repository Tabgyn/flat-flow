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
        var record = Assert.Single(records);
        Assert.Equal("Alice", record.GetField(1).ToString());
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
        var record = Assert.Single(records);
        Assert.Equal("1", record.GetField(0).ToString());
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
