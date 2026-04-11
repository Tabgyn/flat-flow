using FlatFlow;

namespace FlatFlow.Tests.Schema;

public class FixedLengthSchemaTests
{
    [Fact]
    public void Define_SingleField_HasCorrectOffset()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id", f => f.Width(10))
            .Build();

        Assert.Single(schema.Fields);
        Assert.Equal(10, schema.Fields[0].Width);
        Assert.Equal(0, schema.Fields[0].Offset);
        Assert.Equal(10, schema.RecordWidth);
    }

    [Fact]
    public void Define_MultipleFields_OffsetsAreContiguous()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id",          f => f.Width(10))
            .AddField<string>("Name",     f => f.Width(30))
            .AddField<DateTime>("Date",   f => f.Width(8))
            .Build();

        Assert.Equal(0,  schema.Fields[0].Offset);
        Assert.Equal(10, schema.Fields[1].Offset);
        Assert.Equal(40, schema.Fields[2].Offset);
        Assert.Equal(48, schema.RecordWidth);
    }

    [Fact]
    public void Define_ZeroWidth_Throws()
    {
        var ex = Assert.Throws<FlatFlowException>(() =>
            FixedLengthSchema.Define()
                .AddField<int>("Id", f => f.Width(0))
                .Build());

        Assert.Contains("width", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Define_AlignmentAndPadding_StoredOnField()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id", f => f.Width(10).AlignRight().Pad('0'))
            .Build();

        Assert.Equal(Alignment.Right, schema.Fields[0].Alignment);
        Assert.Equal('0', schema.Fields[0].PaddingChar);
    }
}
