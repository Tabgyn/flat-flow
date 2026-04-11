using System.Text;

namespace FlatFlow;

public sealed class ReaderOptions
{
    public static readonly ReaderOptions Default = new();

    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public bool DetectBom { get; init; } = true;
    public string? CommentPrefix { get; init; }

    /// <summary>
    /// Called on each record-level error. Return <see cref="ErrorAction.Throw"/> (default),
    /// <see cref="ErrorAction.Skip"/>, or <see cref="ErrorAction.Collect"/>.
    /// Null means <see cref="ErrorAction.Throw"/>.
    /// </summary>
    public Func<FlatFlowError, ErrorAction>? OnError { get; init; }

    public int BufferSize { get; init; } = 4096;
}
