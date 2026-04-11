namespace FlatFlow;

internal enum TokenizerState
{
    Normal,
    InQuote,
    EscapedQuote,
}
