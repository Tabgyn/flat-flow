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
