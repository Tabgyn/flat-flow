namespace FlatFlow;

public enum TruncationPolicy
{
    /// <summary>Throw a <see cref="FlatFlowException"/> if a value is too long for its field.</summary>
    Throw,

    /// <summary>Silently truncate the value to fit the field width.</summary>
    Silent,
}
