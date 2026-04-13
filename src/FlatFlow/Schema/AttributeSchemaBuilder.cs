using System.Reflection;
using FlatFlow.Attributes;

namespace FlatFlow;

/// <summary>
/// Builds <see cref="DelimitedSchema"/> or <see cref="FixedLengthSchema"/> by reading
/// <see cref="FlatFlow.Attributes"/> annotations from a type.
/// </summary>
public static class AttributeSchemaBuilder
{
    /// <summary>
    /// Builds a <see cref="DelimitedSchema"/> from <typeparamref name="T"/>'s attributes.
    /// <typeparamref name="T"/> must carry <see cref="DelimitedRecordAttribute"/>.
    /// </summary>
    public static DelimitedSchema BuildDelimited<T>()
    {
        var type = typeof(T);
        var rec = type.GetCustomAttribute<DelimitedRecordAttribute>()
            ?? throw new FlatFlowException(
                $"Type '{type.Name}' is missing [DelimitedRecordAttribute]. " +
                $"Annotate the class with [DelimitedRecord(delimiter)] or pass a schema explicitly.");

        bool hasHeader = type.GetCustomAttribute<HasHeaderAttribute>() is not null;

        var builder = DelimitedSchema.Define(o =>
        {
            o.Delimiter(rec.Delimiter);
            o.Quote(rec.QuoteChar);
            if (!rec.TrimWhitespace) o.NoTrimming();
            if (rec.CommentPrefix is not null) o.Comment(rec.CommentPrefix);
            if (hasHeader) o.HasHeader();
        });

        foreach (var prop in CollectFieldProperties(type))
        {
            var convAttr = prop.GetCustomAttribute<FieldConverterAttribute>();
            object? converter = convAttr is not null
                ? Activator.CreateInstance(convAttr.ConverterType)
                : null;

            builder.AddField(prop.PropertyType, prop.Name, converter);
        }

        return builder.Build();
    }

    /// <summary>
    /// Builds a <see cref="FixedLengthSchema"/> from <typeparamref name="T"/>'s attributes.
    /// <typeparamref name="T"/> must carry <see cref="FixedLengthRecordAttribute"/>.
    /// </summary>
    public static FixedLengthSchema BuildFixedLength<T>()
    {
        var type = typeof(T);
        _ = type.GetCustomAttribute<FixedLengthRecordAttribute>()
            ?? throw new FlatFlowException(
                $"Type '{type.Name}' is missing [FixedLengthRecordAttribute]. " +
                $"Annotate the class with [FixedLengthRecord] or pass a schema explicitly.");

        var builder = FixedLengthSchema.Define();

        foreach (var prop in CollectFieldProperties(type))
        {
            var fieldAttr = prop.GetCustomAttribute<FieldAttribute>()
                ?? throw new FlatFlowException($"Internal error: property '{prop.Name}' reached BuildFixedLength without [FieldAttribute].");
            var convAttr = prop.GetCustomAttribute<FieldConverterAttribute>();
            object? converter = convAttr is not null
                ? Activator.CreateInstance(convAttr.ConverterType)
                : null;

            if (fieldAttr.Width <= 0)
                throw new FlatFlowException(
                    $"Property '{type.Name}.{prop.Name}' has [Field(Width=0)]. " +
                    $"Fixed-length fields must specify a positive Width.");

            var align = fieldAttr.Align == RecordAlignment.Right
                ? Alignment.Right
                : Alignment.Left;

            builder.AddField(prop.PropertyType, prop.Name,
                fieldAttr.Width, align, fieldAttr.Padding, converter);
        }

        return builder.Build();
    }

    // Returns properties with [Field] in ascending [Field].Index order.
    // Properties with [FieldIgnored] are excluded entirely.
    private static IReadOnlyList<PropertyInfo> CollectFieldProperties(Type type)
    {
        var props = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetCustomAttribute<FieldIgnoredAttribute>() is null
                     && p.GetCustomAttribute<FieldAttribute>() is not null)
            .OrderBy(p => p.GetCustomAttribute<FieldAttribute>()!.Index)
            .ToList();

        var duplicates = props.GroupBy(p => p.GetCustomAttribute<FieldAttribute>()!.Index)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicates.Count > 0)
            throw new FlatFlowException(
                $"Type '{type.Name}' has duplicate [Field] indices: {string.Join(", ", duplicates)}.");

        return props;
    }
}
