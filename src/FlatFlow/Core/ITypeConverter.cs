namespace FlatFlow;

/// <summary>
/// Converts between <see cref="ReadOnlySpan{T}"/> field values and a CLR type.
/// Implementations must be stateless and thread-safe.
/// </summary>
public interface ITypeConverter<T>
{
    /// <summary>
    /// Parses <paramref name="span"/> into a value of type <typeparamref name="T"/>.
    /// Throw <see cref="FormatException"/> or <see cref="OverflowException"/> on failure.
    /// </summary>
    T Parse(ReadOnlySpan<char> span);

    /// <summary>
    /// Formats <paramref name="value"/> into <paramref name="destination"/>.
    /// Returns the number of characters written.
    /// </summary>
    int Format(T value, Span<char> destination);

    /// <summary>Maximum characters <see cref="Format"/> may write. Used to size the buffer.</summary>
    int MaxFormattedLength { get; }
}
