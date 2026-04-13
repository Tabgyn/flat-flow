namespace FlatFlow.Hierarchical;

/// <summary>Delegate for identifying a record type from a raw line span.</summary>
public delegate bool LineIdentifier(ReadOnlySpan<char> line);
