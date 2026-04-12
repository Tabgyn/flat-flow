namespace FlatFlow.Mapping;

public interface IFieldConverter
{
    object? Parse(ReadOnlySpan<char> span);
    string Format(object? value);
    int MaxFormattedLength { get; }
}
