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

    [Fact]
    public void FlatWriter_ThrowsIfNoAttributeAndNoSchema()
    {
        var stream = new MemoryStream();
        var ex = Assert.Throws<FlatFlowException>(() => new FlatWriter<PlainType>(stream));
        Assert.Contains("DelimitedRecordAttribute", ex.Message);
    }

    [FixedLengthRecord]
    private sealed class FixedProduct
    {
        [Field(1, Width = 5)] public int Id { get; set; }
        [Field(2, Width = 10)] public string Name { get; set; } = "";
    }

    [Fact]
    public void FlatReader_FixedLength_NoSchema_UsesAttributes()
    {
        // "    1Widget    " — Id is 5 chars right-padded with spaces, Name is 10 chars
        var data = "    1Widget    \n    2Gadget    ";
        using var reader = new FlatReader<FixedProduct>(new MemoryStream(Encoding.UTF8.GetBytes(data)));
        var list = reader.Read().ToList();
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Widget", list[0].Name.Trim());
    }

    [Fact]
    public void FlatWriter_FixedLength_NoSchema_UsesAttributes()
    {
        var stream = new MemoryStream();
        using var writer = new FlatWriter<FixedProduct>(stream, new WriterOptions { NewLine = NewLineStyle.Lf });
        writer.Write(new[] { new FixedProduct { Id = 3, Name = "Thing" } });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        // Id=3 in 5 chars left-aligned, Name="Thing" in 10 chars left-aligned
        Assert.Equal("3    Thing     \n", output);
    }

    // A converter that prepends "X-" when formatting and strips it when parsing
    private sealed class PrefixedStringConverter : ITypeConverter<string>
    {
        public string Parse(ReadOnlySpan<char> span) => new string(span).TrimStart('X', '-');
        public int Format(string value, Span<char> destination)
        {
            var result = "X-" + value;
            result.AsSpan().CopyTo(destination);
            return result.Length;
        }
        public int MaxFormattedLength => 102;
    }

    [DelimitedRecord(',')]
    private sealed class TaggedProduct
    {
        [Field(1)] public int Id { get; set; }
        [Field(2), FieldConverter(typeof(PrefixedStringConverter))]
        public string Code { get; set; } = "";
    }

    [Fact]
    public void FlatReader_FieldConverterAttribute_UsedForParsing()
    {
        using var reader = new FlatReader<TaggedProduct>(Csv("1,X-ABC"));
        var list = reader.Read().ToList();
        Assert.Equal("ABC", list[0].Code); // PrefixedStringConverter strips "X-"
    }

    [Fact]
    public void FlatWriter_FieldConverterAttribute_UsedForFormatting()
    {
        var stream = new MemoryStream();
        using var writer = new FlatWriter<TaggedProduct>(stream, new WriterOptions { NewLine = NewLineStyle.Lf });
        writer.Write(new[] { new TaggedProduct { Id = 1, Code = "ABC" } });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("1,X-ABC\n", output); // PrefixedStringConverter adds "X-"
    }
}
