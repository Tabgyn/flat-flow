namespace FlatFlow.Hierarchical;

/// <summary>Marker interface for nodes in a <see cref="FileLayoutDefinition"/>.</summary>
public interface ILayoutNode
{
    Cardinality Cardinality { get; }
}
