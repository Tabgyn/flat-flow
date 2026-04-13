using System.Text;
using FlatFlow.Attributes;

namespace FlatFlow.Tests;

public class FlatReaderAttributeTests
{
    private static Stream Csv(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

    [DelimitedRecord(',')]
    private sealed class Product
    {
        [Field(1)] public int Id { get; set; }
        [Field(2)] public string Name { get; set; } = "";
        [FieldIgnored] public string Scratch { get; set; } = "";
    }

    [Fact]
    public void FlatReader_NoSchema_UsesAttributes()
    {
        using var reader = new FlatReader<Product>(Csv("1,Widget\n2,Gadget"));
        var list = reader.Read().ToList();
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Widget", list[0].Name);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public void FlatWriter_NoSchema_UsesAttributes()
    {
        var stream = new MemoryStream();
        using var writer = new FlatWriter<Product>(stream, new WriterOptions { NewLine = NewLineStyle.Lf });
        writer.Write(new[] { new Product { Id = 3, Name = "Thing" } });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("3,Thing\n", output);
    }

    private sealed class PlainType { }

    [Fact]
    public void FlatReader_ThrowsIfNoAttributeAndNoSchema()
    {
        var ex = Assert.Throws<FlatFlowException>(() => new FlatReader<PlainType>(Csv("hello")));
        Assert.Contains("DelimitedRecordAttribute", ex.Message);
    }
}
