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
    [InlineData("  42  ", 42)]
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
