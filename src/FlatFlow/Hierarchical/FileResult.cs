namespace FlatFlow.Hierarchical;

public sealed class FileResult
{
    private readonly Dictionary<Type, object> _singles = new();
    private readonly List<GroupResult>        _groups  = new();
    private readonly List<FlatFlowError>      _errors  = new();

    internal FileResult() { }

    public IReadOnlyList<GroupResult> Groups => _groups;

    /// <summary>All errors from all categories, ordered by line number.</summary>
    public IReadOnlyList<FlatFlowError> Errors => _errors;

    public bool HasErrors => _errors.Count > 0;

    /// <summary>Returns the single file-level record of type <typeparamref name="T"/>, or null.</summary>
    public T? Get<T>() where T : class =>
        _singles.TryGetValue(typeof(T), out var v) ? (T)v : null;

    internal void SetSingle<T>(T record) where T : class =>
        _singles[typeof(T)] = record;

    internal void AddGroup(GroupResult group) => _groups.Add(group);

    internal void AddError(FlatFlowError error) => _errors.Add(error);

    internal void FinalizeErrors()
    {
        // Merge group errors into file errors (deduplicate by reference), then sort by line number
        var seen = new HashSet<FlatFlowError>(_errors);
        foreach (var g in _groups)
            foreach (var e in g.Errors)
                if (seen.Add(e))
                    _errors.Add(e);
        _errors.Sort((a, b) => a.LineNumber.CompareTo(b.LineNumber));
    }
}
