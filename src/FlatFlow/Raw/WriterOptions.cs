using System.Text;

namespace FlatFlow;

public sealed class WriterOptions
{
    public static readonly WriterOptions Default = new();

    public Encoding Encoding { get; init; } = Encoding.UTF8;
    public NewLineStyle NewLine { get; init; } = NewLineStyle.Environment;
    public TruncationPolicy FieldTruncation { get; init; } = TruncationPolicy.Throw;
}
