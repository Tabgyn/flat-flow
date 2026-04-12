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

    public class SampleRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    [Fact]
    public void CompiledMapper_Map_SetsProperties()
    {
        // Build a schema with two fields matching SampleRecord
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

        var mapper = ReflectionMapperBuilder.Build<SampleRecord>(schema);

        // Simulate RawRecord from tokenizing "7,Alice"
        using var stream = new MemoryStream("7,Alice"u8.ToArray());
        using var raw = new RawFlatReader(stream, schema);
        var record = raw.Read().First();

        var obj = mapper.Map(record);

        Assert.Equal(7, obj.Id);
        Assert.Equal("Alice", obj.Name);
    }

    [Fact]
    public void CompiledMapper_Unmap_FormatsProperties()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

        var mapper = ReflectionMapperBuilder.Build<SampleRecord>(schema);
        var obj = new SampleRecord { Id = 3, Name = "Bob" };

        string[] fields = mapper.Unmap(obj);

        Assert.Equal(new[] { "3", "Bob" }, fields);
    }
}
