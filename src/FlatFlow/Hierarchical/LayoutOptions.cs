namespace FlatFlow.Hierarchical;

public sealed class LayoutOptions
{
    /// <summary>Record-level parse / type conversion errors.</summary>
    public Func<FlatFlowError, ErrorAction>? OnRecordError { get; init; }

    /// <summary>Line matched no record type in the layout.</summary>
    public Func<FlatFlowError, ErrorAction>? OnUnknownRecord { get; init; }

    /// <summary>Record appeared outside its expected position in the sequence.</summary>
    public Func<FlatFlowError, ErrorAction>? OnSequenceViolation { get; init; }

    /// <summary>Validation error raised via a lifecycle hook or FlatFlowValidationException.</summary>
    public Func<FlatFlowError, ErrorAction>? OnValidationError { get; init; }

    /// <summary>Reads the entire file regardless of errors — all handlers set to Collect.</summary>
    public static readonly LayoutOptions AuditMode = new()
    {
        OnRecordError       = _ => ErrorAction.Collect,
        OnUnknownRecord     = _ => ErrorAction.Collect,
        OnSequenceViolation = _ => ErrorAction.Collect,
        OnValidationError   = _ => ErrorAction.Collect,
    };
}
