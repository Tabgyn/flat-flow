using FlatFlow;

namespace FlatFlow.Tests.Converters;

public class EnumConverterTests
{
    public enum Color { Red, Green, Blue }

    private readonly EnumConverter<Color> _sut = new();

    [Theory]
    [InlineData("Red",   Color.Red)]
    [InlineData("Green", Color.Green)]
    [InlineData("Blue",  Color.Blue)]
    [InlineData("red",   Color.Red)]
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
