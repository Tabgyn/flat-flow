using System.Collections.Concurrent;

namespace FlatFlow;

/// <summary>
/// Maps CLR types to their default <see cref="ITypeConverter{T}"/> instances.
/// </summary>
public static class ConverterRegistry
{
    private static readonly ConcurrentDictionary<Type, object> _converters = new();

    static ConverterRegistry()
    {
        Register<int>(new Int32Converter());
        Register<long>(new Int64Converter());
        Register<decimal>(new DecimalConverter());
        Register<double>(new DoubleConverter());
        Register<float>(new SingleConverter());
        Register<bool>(new BooleanConverter());
        Register<DateTime>(new DateTimeConverter());
        Register<Guid>(new GuidConverter());
        Register<char>(new CharConverter());
        Register<string>(new StringConverter());
#if NET6_0_OR_GREATER
        Register<DateOnly>(new DateOnlyConverter());
        Register<TimeOnly>(new TimeOnlyConverter());
#endif
    }

    public static void Register<T>(ITypeConverter<T> converter) =>
        _converters[typeof(T)] = converter;

    public static ITypeConverter<T>? TryGet<T>() =>
        _converters.TryGetValue(typeof(T), out var c) ? (ITypeConverter<T>)c : null;

    public static ITypeConverter<T> Get<T>()
    {
        var converter = TryGet<T>();
        if (converter is null)
            throw new InvalidOperationException(
                $"No converter registered for type {typeof(T).FullName}. " +
                $"Call ConverterRegistry.Register<{typeof(T).Name}>(...) or supply a converter via the schema.");
        return converter;
    }

    public static object? TryGetUntyped(Type type) =>
        _converters.TryGetValue(type, out var c) ? c : null;
}
