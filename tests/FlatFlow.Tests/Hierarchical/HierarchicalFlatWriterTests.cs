using System.Text;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

namespace FlatFlow.Tests.Hierarchical;

public class HierarchicalFlatWriterTests
{
    [DelimitedRecord(',')]
    private sealed class FileHeader  { [Field(1)] public string Code { get; set; } = ""; }

    [DelimitedRecord(',')]
    private sealed class Detail      { [Field(1)] public int Amount { get; set; } }

    [DelimitedRecord(',')]
    private sealed class FileTrailer { [Field(1)] public string Code { get; set; } = ""; }

    private static FileLayoutDefinition SimpleLayout() =>
        FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Record<Detail>(r => r
                .Required().Many()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'D'))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

    [Fact]
    public void Write_ProducesCorrectOutput()
    {
        var stream = new MemoryStream();
        using (var writer = new HierarchicalFlatWriter(stream, SimpleLayout(),
            writerOptions: new WriterOptions { NewLine = NewLineStyle.Lf }))
        {
            writer.Write(w =>
            {
                w.Write(new FileHeader { Code = "header" });
                w.Write(new Detail { Amount = 10 });
                w.Write(new Detail { Amount = 20 });
                w.Write(new FileTrailer { Code = "trailer" });
            });
        }

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("header\n10\n20\ntrailer\n", output);
    }

    [Fact]
    public void Write_WithGroups_ProducesCorrectOutput()
    {
        var layout = FileLayout.Define()
            .Record<FileHeader>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
            .Group(g => g
                .Optional().Many()
                .Record<Detail>(r => r
                    .Required().Many()
                    .IdentifiedBy(line => line.Length > 0 && line[0] == 'D')))
            .Record<FileTrailer>(r => r
                .Optional()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
            .Build();

        var stream = new MemoryStream();
        using (var writer = new HierarchicalFlatWriter(stream, layout,
            writerOptions: new WriterOptions { NewLine = NewLineStyle.Lf }))
        {
            writer.Write(w =>
            {
                w.Write(new FileHeader { Code = "header" });
                w.BeginGroup();
                w.Write(new Detail { Amount = 10 });
                w.Write(new Detail { Amount = 20 });
                w.EndGroup();
                w.BeginGroup();
                w.Write(new Detail { Amount = 30 });
                w.EndGroup();
                w.Write(new FileTrailer { Code = "trailer" });
            });
        }

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("header\n10\n20\n30\ntrailer\n", output);
    }
}
