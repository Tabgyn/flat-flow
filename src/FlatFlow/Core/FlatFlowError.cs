namespace FlatFlow;

/// <summary>Categorises the kind of error that produced a <see cref="FlatFlowError"/>.</summary>
public enum ErrorCategory
{
    Parse,
    Conversion,
    Sequence,
    Validation,
    UnknownRecord,
}

/// <summary>Immutable description of a single record-level error.</summary>
public sealed class FlatFlowError
{
    public FlatFlowError(
        long lineNumber,
        ErrorCategory category,
        string message,
        string rawLine,
        string? recordType = null,
        string? fieldName = null,
        int? fieldIndex = null,
        string? rawValue = null,
        long recordIndex = 0,
        int? groupIndex = null,
        Exception? innerException = null)
    {
        LineNumber = lineNumber;
        Category = category;
        Message = message;
        RawLine = rawLine;
        RecordType = recordType;
        FieldName = fieldName;
        FieldIndex = fieldIndex;
        RawValue = rawValue;
        RecordIndex = recordIndex;
        GroupIndex = groupIndex;
        InnerException = innerException;
    }

    public long LineNumber { get; }
    public ErrorCategory Category { get; }
    public string Message { get; }
    public string RawLine { get; }
    public string? RecordType { get; }
    public string? FieldName { get; }
    public int? FieldIndex { get; }
    public string? RawValue { get; }
    public long RecordIndex { get; }
    public int? GroupIndex { get; }
    public Exception? InnerException { get; }

    public override string ToString() =>
        $"[Line {LineNumber}][{Category}] {Message}" +
        (FieldName is not null ? $" (field: {FieldName})" : string.Empty);
}
