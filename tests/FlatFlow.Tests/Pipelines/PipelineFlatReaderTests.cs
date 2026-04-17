using System.IO.Pipelines;
using System.Text;
using FlatFlow.Attributes;
using FlatFlow.Pipelines;
using Xunit;

namespace FlatFlow.Tests.Pipelines;

public class PipelineFlatReaderTests
{
    private static PipeReader PipeOf(string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return PipeReader.Create(new MemoryStream(bytes));
    }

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
    public async Task ReadAsync_ReturnsTypedRecords()
    {
        using var reader = new PipelineFlatReader<Order>(PipeOf("1,Alice\n2,Bob\n"), OrderSchema());
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Alice", list[0].Name);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public async Task ReadAsync_SkipsHeader_WhenSchemaHasHeader()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .AddField<string>("Name")
            .Build();
        using var reader = new PipelineFlatReader<Order>(PipeOf("Id,Name\n1,Alice\n"), schema);
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        var single = Assert.Single(list);
        Assert.Equal(1, single.Id);
    }

    [Fact]
    public async Task ReadAsync_CollectsErrorsWhenConfigured()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Collect };
        using var reader = new PipelineFlatReader<Order>(PipeOf("bad,Alice\n2,Bob\n"), OrderSchema(), opts);
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        var single = Assert.Single(list);
        Assert.Equal(2, single.Id);
        Assert.Single(reader.Errors);
    }

    [Fact]
    public async Task ReadResultsAsync_NeverThrows()
    {
        using var reader = new PipelineFlatReader<Order>(PipeOf("bad,Alice\n2,Bob\n"), OrderSchema());
        var results = new List<FlatFlowResult<Order>>();
        await foreach (var r in reader.ReadResultsAsync())
            results.Add(r);
        Assert.Equal(2, results.Count);
        Assert.False(results[0].IsSuccess);
        Assert.True(results[1].IsSuccess);
        Assert.Equal(2, results[1].Value.Id);
    }

    [FlatFlow.Attributes.DelimitedRecord(',')]
    private sealed class Product
    {
        [FlatFlow.Attributes.Field(1)] public int Id { get; set; }
        [FlatFlow.Attributes.Field(2)] public string Name { get; set; } = "";
    }

    [Fact]
    public async Task ReadAsync_AttributeBased_Works()
    {
        var pipe = PipeReader.Create(new MemoryStream(Encoding.UTF8.GetBytes("1,Widget\n2,Gadget\n")));
        using var reader = new PipelineFlatReader<Product>(pipe);
        var list = new List<Product>();
        await foreach (var p in reader.ReadAsync())
            list.Add(p);
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Widget", list[0].Name);
    }
}
