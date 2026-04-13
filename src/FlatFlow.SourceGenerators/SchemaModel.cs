// src/FlatFlow.SourceGenerators/SchemaModel.cs
namespace FlatFlow.SourceGenerators;

internal enum SchemaKind { Delimited, FixedLength }
internal enum FieldAlignment { Left, Right }

internal sealed record SchemaModel(
    SchemaKind Kind,
    string Namespace,
    string TypeName,
    char Delimiter,
    char QuoteChar,
    bool HasHeader,
    bool TrimWhitespace,
    string? CommentPrefix,
    IReadOnlyList<FieldModel> Fields);

internal sealed record FieldModel(
    int Index,           // 1-based [Field(index)]
    string PropertyName,
    string PropertyTypeName,    // e.g. "int", "string", "decimal"
    string FullPropertyTypeName, // e.g. "System.Int32"
    bool IsNullable,
    int Width,           // fixed-length only
    FieldAlignment Alignment,
    char Padding,
    string? ConverterTypeName); // null = use ConverterRegistry
