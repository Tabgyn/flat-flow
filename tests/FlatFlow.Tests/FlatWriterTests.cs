using System.Text;

namespace FlatFlow.Tests;

public class FlatWriterTests
{
    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<decimal>("Amount")
            .Build();

    [Fact]
    public void Write_ProducesCorrectCsvOutput()
    {
        var stream = new MemoryStream();
        var opts = new WriterOptions { NewLine = NewLineStyle.Lf };
        using var writer = new FlatWriter<Order>(stream, OrderSchema(), opts);

        writer.Write(new[] {
            new Order { Id = 1, Name = "Alice", Amount = 9.99m },
            new Order { Id = 2, Name = "Bob",   Amount = 19.50m },
        });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("1,Alice,9.99\n2,Bob,19.50\n", output);
    }

    [Fact]
    public async Task WriteAsync_ProducesCorrectCsvOutput()
    {
        var stream = new MemoryStream();
        var opts = new WriterOptions { NewLine = NewLineStyle.Lf };
        using var writer = new FlatWriter<Order>(stream, OrderSchema(), opts);

        await writer.WriteAsync(new[] {
            new Order { Id = 1, Name = "Alice", Amount = 9.99m },
        });
        writer.Flush();

        stream.Position = 0;
        string output = new StreamReader(stream).ReadToEnd();
        Assert.Equal("1,Alice,9.99\n", output);
    }

    [Fact]
    public void RoundTrip_DelimitedSchema()
    {
        var schema = OrderSchema();
        var original = new List<Order>
        {
            new() { Id = 1, Name = "Alice", Amount = 9.99m },
            new() { Id = 2, Name = "Bob",   Amount = 19.50m },
        };

        byte[] buffer;
        using (var stream = new MemoryStream())
        {
            using (var writer = new FlatWriter<Order>(stream, schema, new WriterOptions { NewLine = NewLineStyle.Lf }))
            {
                writer.Write(original);
                writer.Flush();
            }
            buffer = stream.ToArray();
        }

        var readStream = new MemoryStream(buffer);
        using var reader = new FlatReader<Order>(readStream, schema);
        var roundTripped = reader.Read().ToList();

        Assert.Equal(2, roundTripped.Count);
        Assert.Equal(1, roundTripped[0].Id);
        Assert.Equal("Alice", roundTripped[0].Name);
        Assert.Equal(9.99m, roundTripped[0].Amount);
    }

    [Fact]
    public void RoundTrip_FixedLengthSchema()
    {
        var schema = FixedLengthSchema.Define()
            .AddField<int>("Id",     f => f.Width(5).AlignRight().Pad('0'))
            .AddField<string>("Name", f => f.Width(10).AlignLeft())
            .Build();

        var original = new List<Order>
        {
            new() { Id = 1, Name = "Alice", Amount = 0 },
        };

        var stream = new MemoryStream();
        using (var writer = new FlatWriter<Order>(stream, schema))
        {
            writer.Write(original);
            writer.Flush();
        }

        var buffer = stream.ToArray();
        using var readStream = new MemoryStream(buffer);
        using var reader = new FlatReader<Order>(readStream, schema);
        var result = reader.Read().ToList();

        Assert.Single(result);
        Assert.Equal(1, result[0].Id);
        Assert.Equal("Alice", result[0].Name.TrimEnd());
    }
}
