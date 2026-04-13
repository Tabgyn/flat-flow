namespace FlatFlow.Attributes;

/// <summary>
/// Triggers source generation of a typed flat-file writer for the decorated type.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateFlatWriterAttribute : Attribute { }
