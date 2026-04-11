using System.Buffers;

namespace FlatFlow;

/// <summary>
/// Stateless parser for a single delimited line.
/// Uses pooled scratch buffers during parsing; the returned <see cref="RawRecord"/> owns its own
/// small copies. The zero-allocation hot path is provided by <see cref="RawFlatReader"/> which
/// reuses persistent buffers across records.
/// </summary>
public sealed class DelimitedTokenizer
{
    private readonly char _delimiter;
    private readonly char _quote;

    public DelimitedTokenizer(char delimiter, char quote = '"')
    {
        _delimiter = delimiter;
        _quote = quote;
    }

    public RawRecord Tokenize(ReadOnlySpan<char> line)
    {
        char[] unescapedBuf = ArrayPool<char>.Shared.Rent(line.Length == 0 ? 1 : line.Length);
        (int Start, int Length)[] fieldIndex = ArrayPool<(int, int)>.Shared.Rent(64);

        try
        {
            int writePos = 0;
            int fieldCount = 0;
            int fieldStart = 0;

            var state = TokenizerState.Normal;
            int i = 0;

            while (i < line.Length)
            {
                char c = line[i];

                switch (state)
                {
                    case TokenizerState.Normal:
                        if (c == _quote && writePos == fieldStart)
                        {
                            // Opening quote — only valid at the start of a field (RFC 4180).
                            state = TokenizerState.InQuote;
                        }
                        else if (c == _delimiter)
                        {
                            if (fieldCount >= fieldIndex.Length)
                                GrowFieldIndex(ref fieldIndex, fieldCount);
                            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);
                            fieldStart = writePos;
                        }
                        else
                        {
                            unescapedBuf[writePos++] = c;
                        }
                        break;

                    case TokenizerState.InQuote:
                        if (c == _quote)
                            state = TokenizerState.EscapedQuote;
                        else
                            unescapedBuf[writePos++] = c;
                        break;

                    case TokenizerState.EscapedQuote:
                        if (c == _quote)
                        {
                            unescapedBuf[writePos++] = _quote;
                            state = TokenizerState.InQuote;
                        }
                        else if (c == _delimiter)
                        {
                            if (fieldCount >= fieldIndex.Length)
                                GrowFieldIndex(ref fieldIndex, fieldCount);
                            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);
                            fieldStart = writePos;
                            state = TokenizerState.Normal;
                        }
                        else
                        {
                            unescapedBuf[writePos++] = c;
                            state = TokenizerState.Normal;
                        }
                        break;
                }
                i++;
            }

            if (state == TokenizerState.InQuote)
                throw new FlatFlowException(
                    $"Unclosed quoted field detected. Ensure all quoted fields have a closing quote character ('{_quote}').");

            if (fieldCount >= fieldIndex.Length)
                GrowFieldIndex(ref fieldIndex, fieldCount);
            fieldIndex[fieldCount++] = (fieldStart, writePos - fieldStart);

            var ownedIndex = new (int, int)[fieldCount];
            Array.Copy(fieldIndex, ownedIndex, fieldCount);

            var ownedBuf = new char[writePos == 0 ? 0 : writePos];
            if (writePos > 0)
                Array.Copy(unescapedBuf, ownedBuf, writePos);

            return new RawRecord(ownedBuf.AsSpan(), ownedIndex, fieldCount);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(unescapedBuf);
            ArrayPool<(int, int)>.Shared.Return(fieldIndex);
        }
    }

    private static void GrowFieldIndex(ref (int, int)[] fieldIndex, int currentCount)
    {
        var larger = ArrayPool<(int, int)>.Shared.Rent(currentCount * 2);
        Array.Copy(fieldIndex, larger, currentCount);
        ArrayPool<(int, int)>.Shared.Return(fieldIndex);
        fieldIndex = larger;
    }
}
