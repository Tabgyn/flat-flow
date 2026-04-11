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
