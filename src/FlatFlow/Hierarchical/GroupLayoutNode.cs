namespace FlatFlow.Hierarchical;

/// <summary>
/// A group is a repeating section of the file, containing an ordered set of child nodes.
/// </summary>
public sealed class GroupLayoutNode : ILayoutNode
{
    internal GroupLayoutNode(Cardinality cardinality, IReadOnlyList<ILayoutNode> children)
    {
        Cardinality = cardinality;
        Children    = children;
    }

    public Cardinality Cardinality { get; }
    public IReadOnlyList<ILayoutNode> Children { get; }
}
