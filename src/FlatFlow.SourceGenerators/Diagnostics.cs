// src/FlatFlow.SourceGenerators/Diagnostics.cs
using Microsoft.CodeAnalysis;

namespace FlatFlow.SourceGenerators;

internal static class Diagnostics
{
    public static readonly DiagnosticDescriptor MissingRecordAttribute = new(
        id:             "FF0001",
        title:          "Missing record attribute",
        messageFormat:  "Type '{0}' has neither [DelimitedRecord] nor [FixedLengthRecord]",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoFieldsDefined = new(
        id:             "FF0002",
        title:          "No fields defined",
        messageFormat:  "Type '{0}' has no properties annotated with [Field]",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor FixedLengthZeroWidth = new(
        id:             "FF0003",
        title:          "Field width is zero",
        messageFormat:  "Property '{0}.{1}' has [Field(Width=0)]. Fixed-length fields require Width > 0.",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor OnErrorWithReadResults = new(
        id:             "FF0004",
        title:          "OnError with ReadResults",
        messageFormat:  "Setting ReaderOptions.OnError and calling ReadResults() is a conflict. Remove OnError.",
        category:       "FlatFlow",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
