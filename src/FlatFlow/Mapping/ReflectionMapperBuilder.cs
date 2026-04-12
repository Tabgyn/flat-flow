using System.Collections.Concurrent;

namespace FlatFlow.Mapping;

internal static class ReflectionMapperBuilder
{
    // One cache entry per (T, schema-identity) — keyed by type for now.
    // Schema changes require a new reader anyway, so type-keyed cache is sufficient
    // for typical usage patterns.
    private static readonly ConcurrentDictionary<Type, object> _cache = new();

    internal static CompiledMapper<T> Build<T>(DelimitedSchema schema) =>
        BuildCore<T>(schema.Fields);

    internal static CompiledMapper<T> Build<T>(FixedLengthSchema schema) =>
        BuildCore<T>(schema.Fields);

    private static CompiledMapper<T> BuildCore<T>(IReadOnlyList<FieldDescriptor> fields)
    {
        // Bypass cache in tests if needed; for production this is fine because
        // FlatReader<T> is constructed per-operation and schemas rarely differ per type.
        var factory = CompiledMapper<T>.BuildFactory();
        var props = typeof(T).GetProperties(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        var propByName = props.ToDictionary(
            p => p.Name,
            p => p,
            StringComparer.OrdinalIgnoreCase);

        var entries = new List<CompiledMapper<T>.FieldEntry>();
        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            if (field.IsIgnored) continue;

            if (!propByName.TryGetValue(field.Name, out var prop))
                throw new FlatFlowException(
                    $"Type '{typeof(T).Name}' has no public property named '{field.Name}'. " +
                    $"Schema field names must match property names (case-insensitive).");

            var converter = ResolveConverter(field);
            entries.Add(new CompiledMapper<T>.FieldEntry
            {
                Descriptor  = field,
                Converter   = converter,
                Set         = CompiledMapper<T>.BuildSetter(prop),
                Get         = CompiledMapper<T>.BuildGetter(prop),
                SchemaIndex = i,
            });
        }
        return new CompiledMapper<T>(factory, entries.ToArray());
    }

    private static IFieldConverter ResolveConverter(FieldDescriptor field)
    {
        object? raw = field.Converter ?? ConverterRegistry.TryGetUntyped(field.FieldType);
        if (raw is null)
            throw new FlatFlowException(
                $"No converter registered for type '{field.FieldType.Name}'. " +
                $"Call ConverterRegistry.Register<{field.FieldType.Name}>(...) or supply a " +
                $"converter via the schema field options.");

        // Wrap the ITypeConverter<TField> in an IFieldConverter using a generic helper
        var wrapperType = typeof(FieldConverter<>).MakeGenericType(field.FieldType);
        return (IFieldConverter)Activator.CreateInstance(wrapperType, raw)!;
    }
}
