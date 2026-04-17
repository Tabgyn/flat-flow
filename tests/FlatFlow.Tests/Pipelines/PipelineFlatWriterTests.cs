using System.IO.Pipelines;
using System.Text;
using FlatFlow.Pipelines;
using Xunit;

namespace FlatFlow.Tests.Pipelines;

public class PipelineFlatWriterTests
{
    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static DelimitedSchema OrderSchema() =>
        DelimitedSchema.Define(o => o.Delimiter(','))
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();

    [Fact]
    public async Task WriteAsync_ProducesCorrectOutput()
    {
        var pipe = new Pipe();
        var writer = new PipelineFlatWriter<Order>(pipe.Writer, OrderSchema(),
            new WriterOptions { NewLine = NewLineStyle.Lf });

        await writer.WriteAsync(new[]
        {
            new Order { Id = 1, Name = "Alice" },
            new Order { Id = 2, Name = "Bob" },
        });
        await writer.FlushAsync();
        pipe.Writer.Complete();

        var readResult = await pipe.Reader.ReadAsync();
        var ms = new System.IO.MemoryStream();
        foreach (var segment in readResult.Buffer)
            ms.Write(segment.Span);
        string output = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Equal("1,Alice\n2,Bob\n", output);
    }

    [Fact]
    public async Task RoundTrip_WriteAndReadViaReader()
    {
        var pipe = new Pipe();
        var schema = OrderSchema();

        var writer = new PipelineFlatWriter<Order>(pipe.Writer, schema,
            new WriterOptions { NewLine = NewLineStyle.Lf });
        await writer.WriteAsync(new[] { new Order { Id = 7, Name = "Carol" } });
        await writer.FlushAsync();
        pipe.Writer.Complete();

        using var pipeReader = new PipelineFlatReader<Order>(pipe.Reader, schema);
        var list = new List<Order>();
        await foreach (var order in pipeReader.ReadAsync())
            list.Add(order);

        Assert.Single(list);
        Assert.Equal(7, list[0].Id);
        Assert.Equal("Carol", list[0].Name);
    }
}
