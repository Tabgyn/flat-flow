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
    public void Tokenize_SingleField_NoDelimiter()
    {
        var record = Tokenize("only");
        Assert.Equal(1, record.FieldCount);
        Assert.Equal("only", record.GetField(0).ToString());
    }

    [Fact]
    public void Tokenize_QuotedFieldWithDelimiter_PreservesDelimiter()
    {
        var record = Tokenize("\"a,b\",c");
        Assert.Equal(2, record.FieldCount);
        Assert.Equal("a,b", record.GetField(0).ToString());
        Assert.Equal("c",   record.GetField(1).ToString());
    }

    [Fact]
    public void Tokenize_TrailingDelimiter_LastFieldEmpty()
    {
        var record = Tokenize("a,b,");
        Assert.Equal(3, record.FieldCount);
        Assert.Equal(string.Empty, record.GetField(2).ToString());
    }
}
