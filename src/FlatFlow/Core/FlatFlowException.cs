namespace FlatFlow;

/// <summary>Thrown when a fatal error occurs during reading or writing.</summary>
public sealed class FlatFlowException : Exception
{
    public FlatFlowException(FlatFlowError error)
        : base(error.ToString(), error.InnerException)
    {
        Error = error;
    }

    public FlatFlowException(string message) : base(message) { Error = null; }

    /// <summary>The structured error that triggered this exception, if available.</summary>
    public FlatFlowError? Error { get; }
}
