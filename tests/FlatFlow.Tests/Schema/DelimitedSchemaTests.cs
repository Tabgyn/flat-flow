using FlatFlow;

namespace FlatFlow.Tests.Schema;

public class DelimitedSchemaTests
{
    [Fact]
    public void Define_MinimalSchema_HasOneField()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .Build();

        Assert.Single(schema.Fields);
        Assert.Equal("Id", schema.Fields[0].Name);
        Assert.Equal(typeof(int), schema.Fields[0].FieldType);
        Assert.Equal(',', schema.Delimiter);
    }

    [Fact]
    public void Define_MultipleFields_IndexesCorrectly()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<DateTime>("CreatedAt")
            .Build();

        Assert.Equal(3, schema.Fields.Count);
        Assert.Equal("Name", schema.Fields[1].Name);
        Assert.Equal(1, schema.Fields[1].Index);
    }

    [Fact]
    public void Define_DuplicateFieldName_Throws()
    {
        var ex = Assert.Throws<FlatFlowException>(() =>
            DelimitedSchema.Define(opts => opts.Delimiter(','))
                .AddField<int>("Id")
                .AddField<string>("Id")
                .Build());

        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Define_HasHeader_SetsFlag()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .Build();

        Assert.True(schema.HasHeader);
    }

    [Fact]
    public void Define_IgnoredField_MarkedIgnored()
    {
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<int>("Id")
            .AddIgnoredField()
            .AddField<string>("Name")
            .Build();

        Assert.Equal(3, schema.Fields.Count);
        Assert.True(schema.Fields[1].IsIgnored);
    }

    [Fact]
    public void Define_CustomConverter_StoredOnField()
    {
        var converter = new StubConverter();
        var schema = DelimitedSchema.Define(opts => opts.Delimiter(','))
            .AddField<string>("Name", f => f.UseConverter(converter))
            .Build();

        Assert.Same(converter, schema.Fields[0].Converter);
    }

    private sealed class StubConverter : ITypeConverter<string>
    {
        public int MaxFormattedLength => 100;
        public string Parse(ReadOnlySpan<char> span) => span.ToString();
        public int Format(string value, Span<char> destination)
        {
            value.AsSpan().CopyTo(destination);
            return value.Length;
        }
    }
}
