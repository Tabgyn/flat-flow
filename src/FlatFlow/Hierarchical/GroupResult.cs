namespace FlatFlow.Hierarchical;

public sealed class GroupResult
{
    private readonly Dictionary<Type, object> _singles = new();
    private readonly Dictionary<Type, object> _many    = new();

    internal GroupResult(int groupIndex)
    {
        GroupIndex = groupIndex;
        Errors     = new List<FlatFlowError>();
    }

    public int GroupIndex { get; }
    public IReadOnlyList<FlatFlowError> Errors { get; }

    /// <summary>Returns the single record of type <typeparamref name="T"/>, or null if absent.</summary>
    public T? Get<T>() where T : class =>
        _singles.TryGetValue(typeof(T), out var v) ? (T)v : null;

    /// <summary>Returns all records of type <typeparamref name="T"/> in this group.</summary>
    public IReadOnlyList<T> GetMany<T>() where T : class =>
        _many.TryGetValue(typeof(T), out var v) ? (IReadOnlyList<T>)v : Array.Empty<T>();

    internal void AddSingle<T>(T record) where T : class =>
        _singles[typeof(T)] = record;

    internal void AddMany<T>(T record) where T : class
    {
        if (!_many.TryGetValue(typeof(T), out var list))
            _many[typeof(T)] = list = new List<T>();
        ((List<T>)list).Add(record);
    }

    internal void AddError(FlatFlowError error) =>
        ((List<FlatFlowError>)Errors).Add(error);
}
