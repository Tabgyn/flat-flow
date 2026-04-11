namespace FlatFlow;

/// <summary>Determines what happens when a record-level error occurs during reading.</summary>
public enum ErrorAction
{
    /// <summary>Rethrow the error as a <see cref="FlatFlowException"/> immediately (default).</summary>
    Throw,

    /// <summary>Discard the offending record and continue reading.</summary>
    Skip,

    /// <summary>Discard the record, add the error to the reader's Errors list, and continue.</summary>
    Collect,
}
