using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

namespace FlatFlow.Tests.Hierarchical;

public class FileLayoutTests
{
    [DelimitedRecord(',')]
    private sealed class Header  { [Field(1)] public string Tag { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class Detail  { [Field(1)] public int Amount { get; set; } }

    [DelimitedRecord(',')]
    private sealed class Trailer { [Field(1)] public string Tag { get; set; } = ""; }

    [Fact]
    public void FileLayoutDefinition_HasExpectedNodes()
    {
        var layout = FileLayout.Define()
            .Record<Header>(r => r.Optional().IdentifiedBy(line => line[0] == 'H'))
            .Record<Detail>(r => r.Required().Many().IdentifiedBy(line => line[0] == 'D'))
            .Record<Trailer>(r => r.Optional().IdentifiedBy(line => line[0] == 'T'))
            .Build();

        Assert.Equal(3, layout.Nodes.Count);
        Assert.IsType<RecordLayoutNode<Header>>(layout.Nodes[0]);
        Assert.IsType<RecordLayoutNode<Detail>>(layout.Nodes[1]);
        Assert.IsType<RecordLayoutNode<Trailer>>(layout.Nodes[2]);
    }

    [Fact]
    public void RecordLayoutNode_Cardinality_Required_Many()
    {
        var layout = FileLayout.Define()
            .Record<Detail>(r => r.Required().Many().IdentifiedBy(line => line[0] == 'D'))
            .Build();

        var node = (RecordLayoutNode<Detail>)layout.Nodes[0];
        Assert.True(node.Cardinality.IsRequired);
        Assert.True(node.Cardinality.AllowMany);
    }

    [Fact]
    public void IdentificationPredicate_MatchesCorrectLine()
    {
        var layout = FileLayout.Define()
            .Record<Header>(r => r.Optional().IdentifiedBy(line => line[0] == 'H'))
            .Build();

        var node = (RecordLayoutNode<Header>)layout.Nodes[0];
        Assert.True(node.Identify("HEADER".AsSpan()));
        Assert.False(node.Identify("DETAIL".AsSpan()));
    }
}
