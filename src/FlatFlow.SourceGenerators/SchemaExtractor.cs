// src/FlatFlow.SourceGenerators/SchemaExtractor.cs
using Microsoft.CodeAnalysis;

namespace FlatFlow.SourceGenerators;

internal static class SchemaExtractor
{
    private const string DelimitedRecordAttr    = "FlatFlow.Attributes.DelimitedRecordAttribute";
    private const string FixedLengthRecordAttr  = "FlatFlow.Attributes.FixedLengthRecordAttribute";
    private const string HasHeaderAttr          = "FlatFlow.Attributes.HasHeaderAttribute";
    private const string FieldAttr              = "FlatFlow.Attributes.FieldAttribute";
    private const string FieldConverterAttr     = "FlatFlow.Attributes.FieldConverterAttribute";
    private const string FieldIgnoredAttr       = "FlatFlow.Attributes.FieldIgnoredAttribute";

    internal static SchemaModel? TryExtract(
        INamedTypeSymbol typeSymbol,
        SourceProductionContext ctx)
    {
        var delimitedAttr    = GetAttribute(typeSymbol, DelimitedRecordAttr);
        var fixedLengthAttr  = GetAttribute(typeSymbol, FixedLengthRecordAttr);

        if (delimitedAttr is null && fixedLengthAttr is null)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.MissingRecordAttribute,
                typeSymbol.Locations.FirstOrDefault(),
                typeSymbol.Name));
            return null;
        }

        var kind = delimitedAttr is not null ? SchemaKind.Delimited : SchemaKind.FixedLength;
        char delimiter = kind == SchemaKind.Delimited
            ? (char)(delimitedAttr!.ConstructorArguments.FirstOrDefault().Value ?? ',')
            : '\0';
        char quoteChar = kind == SchemaKind.Delimited
            ? GetNamedChar(delimitedAttr!, "QuoteChar", '"')
            : '\0';
        bool hasHeader    = GetAttribute(typeSymbol, HasHeaderAttr) is not null;
        bool trimWs       = kind == SchemaKind.Delimited && GetNamedBool(delimitedAttr!, "TrimWhitespace", true);
        string? commentPfx = kind == SchemaKind.Delimited
            ? GetNamedString(delimitedAttr!, "CommentPrefix")
            : null;

        var fields = new List<FieldModel>();
        foreach (var member in typeSymbol.GetMembers().OfType<IPropertySymbol>())
        {
            if (GetAttribute(member, FieldIgnoredAttr) is not null) continue;
            var fieldAttr = GetAttribute(member, FieldAttr);
            if (fieldAttr is null) continue;

            int index = fieldAttr.ConstructorArguments.Length > 0
                ? (int)(fieldAttr.ConstructorArguments[0].Value ?? 0)
                : 0;
            int width   = (int)(GetNamedValue(fieldAttr, "Width") ?? 0);
            var alignRaw = GetNamedValue(fieldAttr, "Align");
            var align = alignRaw is int a && (FlatFlow.Attributes.RecordAlignment)a == FlatFlow.Attributes.RecordAlignment.Right
                ? FieldAlignment.Right
                : FieldAlignment.Left;
            char pad    = (char)(GetNamedValue(fieldAttr, "Padding") ?? ' ');

            var convAttr = GetAttribute(member, FieldConverterAttr);
            string? converterType = convAttr is not null && convAttr.ConstructorArguments.Length > 0
                ? ((INamedTypeSymbol?)convAttr.ConstructorArguments[0].Value)?.ToDisplayString()
                : null;

            bool nullable = member.Type.NullableAnnotation == NullableAnnotation.Annotated;

            fields.Add(new FieldModel(
                Index: index,
                PropertyName: member.Name,
                PropertyTypeName: member.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                FullPropertyTypeName: member.Type.ToDisplayString(),
                IsNullable: nullable,
                Width: width,
                Alignment: align,
                Padding: pad,
                ConverterTypeName: converterType));
        }

        if (fields.Count == 0)
        {
            ctx.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.NoFieldsDefined,
                typeSymbol.Locations.FirstOrDefault(),
                typeSymbol.Name));
            return null;
        }

        var ns = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString();

        return new SchemaModel(
            Kind: kind,
            Namespace: ns,
            TypeName: typeSymbol.Name,
            Delimiter: delimiter,
            QuoteChar: quoteChar,
            HasHeader: hasHeader,
            TrimWhitespace: trimWs,
            CommentPrefix: commentPfx,
            Fields: fields.OrderBy(f => f.Index).ToList());
    }

    private static AttributeData? GetAttribute(ISymbol symbol, string fullName) =>
        symbol.GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == fullName);

    private static char GetNamedChar(AttributeData attr, string name, char @default)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value is char c ? c : @default;
    }

    private static bool GetNamedBool(AttributeData attr, string name, bool @default)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value is bool b ? b : @default;
    }

    private static string? GetNamedString(AttributeData attr, string name)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value as string;
    }

    private static object? GetNamedValue(AttributeData attr, string name)
    {
        var arg = attr.NamedArguments.FirstOrDefault(n => n.Key == name);
        return arg.Value.Value;
    }
}
