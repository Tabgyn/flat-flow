namespace FlatFlow.Attributes;

/// <summary>
/// Triggers source generation of a typed flat-file reader for the decorated type.
/// The type must also carry <see cref="DelimitedRecordAttribute"/> or
/// <see cref="FixedLengthRecordAttribute"/> and have fields annotated with
/// <see cref="FieldAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateFlatReaderAttribute : Attribute { }
