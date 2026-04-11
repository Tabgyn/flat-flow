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

        writer.WriteRecord(new[] { "1", "Alice" });
        writer.WriteRecord(new[] { "2", "Bob" });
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
        writer.WriteRecord(new[] { "Smith, Jr" });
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
        writer.WriteRecord(new[] { "42", "Alice" });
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
            () => writer.WriteRecord(new[] { "TooLong" }));
        Assert.Contains("truncat", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Write_FieldContainingQuote_EscapesWithDoubledQuote()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<string>("Quote")
            .Build();

        using var ms = new MemoryStream();
        using var writer = new RawFlatWriter(ms, schema);
        writer.WriteRecord(new[] { "She said \"hi\"" });
        writer.Flush();

        var result = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("\"She said \"\"hi\"\"\"", result);
    }
}
