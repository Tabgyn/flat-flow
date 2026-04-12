using FlatFlow.Mapping;

namespace FlatFlow.Tests.Mapping;

public class CompiledMapperTests
{
    [Fact]
    public void FieldConverter_Parse_ReturnsBoxedValue()
    {
        IFieldConverter fc = new FieldConverter<int>(new Int32Converter());
        object? result = fc.Parse("42".AsSpan());
        Assert.Equal(42, result);
    }

    [Fact]
    public void FieldConverter_Format_ReturnsString()
    {
        IFieldConverter fc = new FieldConverter<int>(new Int32Converter());
        string result = fc.Format(42);
        Assert.Equal("42", result);
    }
}
