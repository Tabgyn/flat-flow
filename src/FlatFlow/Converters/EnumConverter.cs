namespace FlatFlow;

public sealed class EnumConverter<TEnum> : ITypeConverter<TEnum>
    where TEnum : struct, Enum
{
    public int MaxFormattedLength => 64;

    public TEnum Parse(ReadOnlySpan<char> span)
    {
        if (Enum.TryParse<TEnum>(span.ToString(), ignoreCase: true, out var result))
            return result;
        throw new ArgumentException(
            $"'{span.ToString()}' is not a valid value for {typeof(TEnum).Name}.");
    }

    public int Format(TEnum value, Span<char> destination)
    {
        var name = value.ToString();
        name.AsSpan().CopyTo(destination);
        return name.Length;
    }
}
