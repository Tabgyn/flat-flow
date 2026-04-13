namespace FlatFlow.Hierarchical;

/// <summary>Immutable description of a multi-record flat file's structure.</summary>
public sealed class FileLayoutDefinition
{
    internal FileLayoutDefinition(IReadOnlyList<ILayoutNode> nodes) => Nodes = nodes;
    public IReadOnlyList<ILayoutNode> Nodes { get; }
}
