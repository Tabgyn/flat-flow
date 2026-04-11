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
