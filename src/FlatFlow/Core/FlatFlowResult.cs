namespace FlatFlow;

/// <summary>
/// Per-record discriminated union — either a successfully parsed value or an error.
/// Produced by <c>FlatReader&lt;T&gt;.ReadResults()</c>.
/// </summary>
public readonly struct FlatFlowResult<T>
{
    private FlatFlowResult(T value)
    {
        IsSuccess = true;
        Value = value;
        Error = null;
    }

    private FlatFlowResult(FlatFlowError error)
    {
        IsSuccess = false;
        Value = default!;
        Error = error;
    }

    public bool IsSuccess { get; }

    /// <summary>Valid when <see cref="IsSuccess"/> is <c>true</c>.</summary>
    public T Value { get; }

    /// <summary>Valid when <see cref="IsSuccess"/> is <c>false</c>.</summary>
    public FlatFlowError? Error { get; }

    public void Deconstruct(out bool isSuccess, out T value, out FlatFlowError? error)
    {
        isSuccess = IsSuccess;
        value = Value;
        error = Error;
    }

    public static FlatFlowResult<T> Ok(T value) => new(value);
    public static FlatFlowResult<T> Fail(FlatFlowError error) => new(error);
}
