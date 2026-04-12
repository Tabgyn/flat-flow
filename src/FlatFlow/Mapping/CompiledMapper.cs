using System.Linq.Expressions;

namespace FlatFlow.Mapping;

internal sealed class CompiledMapper<T>
{
    internal sealed class FieldEntry
    {
        internal required FieldDescriptor Descriptor { get; init; }
        internal required IFieldConverter Converter { get; init; }
        internal required Action<T, object?> Set { get; init; }
        internal required Func<T, object?> Get { get; init; }
        internal required int SchemaIndex { get; init; }
    }

    private readonly Func<T> _factory;
    private readonly FieldEntry[] _entries;

    internal CompiledMapper(Func<T> factory, FieldEntry[] entries)
    {
        _factory = factory;
        _entries = entries;
    }

    internal T Map(RawRecord record)
    {
        var instance = _factory();
        foreach (var entry in _entries)
        {
            ReadOnlySpan<char> span = record.GetField(entry.SchemaIndex);
            if (entry.Descriptor.Width > 0)
                span = FixedLengthTokenizer.StripPadding(span, entry.Descriptor.Alignment, entry.Descriptor.PaddingChar);
            object? value = entry.Converter.Parse(span);
            if (value is null && entry.Descriptor.FieldType.IsValueType &&
                Nullable.GetUnderlyingType(entry.Descriptor.FieldType) is null)
            {
                throw new FlatFlowException(
                    $"Converter returned null for non-nullable field '{entry.Descriptor.Name}' " +
                    $"(type {entry.Descriptor.FieldType.Name}).");
            }
            entry.Set(instance, value);
        }
        return instance;
    }

    /// <summary>
    /// Returns one formatted string per entry, in schema-index order.
    /// </summary>
    internal string[] Unmap(T instance)
    {
        var result = new string[_entries.Length];
        for (int i = 0; i < _entries.Length; i++)
        {
            object? value = _entries[i].Get(instance);
            result[i] = _entries[i].Converter.Format(value);
        }
        return result;
    }

    // --- Expression helpers ---

    internal static Func<T> BuildFactory()
    {
        var ctor = typeof(T).GetConstructor(Type.EmptyTypes)
            ?? throw new FlatFlowException(
                $"Type '{typeof(T).Name}' has no public parameterless constructor. " +
                $"FlatReader<T> requires a public parameterless constructor.");
        var newExpr = Expression.New(ctor);
        return Expression.Lambda<Func<T>>(newExpr).Compile();
    }

    internal static Action<T, object?> BuildSetter(System.Reflection.PropertyInfo prop)
    {
        var targetParam = Expression.Parameter(typeof(T), "t");
        var valueParam  = Expression.Parameter(typeof(object), "v");
        var castValue   = Expression.Convert(valueParam, prop.PropertyType);
        var setProp     = Expression.Assign(Expression.Property(targetParam, prop), castValue);
        return Expression.Lambda<Action<T, object?>>(setProp, targetParam, valueParam).Compile();
    }

    internal static Func<T, object?> BuildGetter(System.Reflection.PropertyInfo prop)
    {
        var targetParam = Expression.Parameter(typeof(T), "t");
        var getProp     = Expression.Property(targetParam, prop);
        var box         = Expression.Convert(getProp, typeof(object));
        return Expression.Lambda<Func<T, object?>>(box, targetParam).Compile();
    }
}
