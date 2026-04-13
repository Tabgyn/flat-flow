namespace FlatFlow.Hierarchical;

/// <summary>Base class for tagged record entries yielded by streaming reads.</summary>
public abstract class FlatEntry
{
    public long LineNumber { get; init; }
    public int? GroupIndex { get; init; }
}

/// <summary>A single typed record with its file position and group context.</summary>
public sealed class FlatEntry<T> : FlatEntry
{
    public FlatEntry(T record, long lineNumber)
    {
        Record     = record;
        LineNumber = lineNumber;
    }
    public T Record { get; }
}
