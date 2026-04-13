using FlatFlow.Attributes;

namespace FlatFlow.Tests.Schema;

public class AttributeSchemaBuilderTests
{
    [DelimitedRecord(',')]
    [HasHeader]
    private sealed class DelimitedOrder
    {
        [Field(1)] public int Id { get; set; }
        [Field(2)] public string Name { get; set; } = "";
        [Field(3)] public decimal Amount { get; set; }
        [FieldIgnored] public string Internal { get; set; } = "";
    }

    [Fact]
    public void BuildDelimitedSchema_ReadsDelimiterAndHeader()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        Assert.Equal(',', schema.Delimiter);
        Assert.True(schema.HasHeader);
    }

    [Fact]
    public void BuildDelimitedSchema_FieldsAreInIndexOrder()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        Assert.Equal(3, schema.Fields.Count(f => !f.IsIgnored));
        Assert.Equal("Id",     schema.Fields[0].Name);
        Assert.Equal("Name",   schema.Fields[1].Name);
        Assert.Equal("Amount", schema.Fields[2].Name);
    }

    [Fact]
    public void BuildDelimitedSchema_IgnoredPropertyIsExcludedFromSchema()
    {
        var schema = AttributeSchemaBuilder.BuildDelimited<DelimitedOrder>();
        // FieldIgnored properties are not added to the schema at all
        Assert.DoesNotContain(schema.Fields, f => f.Name == "Internal");
    }

    [Fact]
    public void BuildSchema_ThrowsIfNoRecordAttribute()
    {
        var ex = Assert.Throws<FlatFlowException>(
            () => AttributeSchemaBuilder.BuildDelimited<string>());
        Assert.Contains("DelimitedRecordAttribute", ex.Message);
    }
}
