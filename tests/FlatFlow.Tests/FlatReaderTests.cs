using System.Text;

namespace FlatFlow.Tests;

public class FlatReaderTests
{
    private static Stream Csv(string content) =>
        new MemoryStream(Encoding.UTF8.GetBytes(content));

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
    public void Read_ReturnsTypedRecords()
    {
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\n2,Bob,19.50"), OrderSchema());
        var list = reader.Read().ToList();
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal("Alice", list[0].Name);
        Assert.Equal(9.99m, list[0].Amount);
        Assert.Equal(2, list[1].Id);
    }

    [Fact]
    public void Read_SkipsHeader_WhenSchemaHasHeader()
    {
        var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
            .AddField<int>("Id")
            .AddField<string>("Name")
            .AddField<decimal>("Amount")
            .Build();
        using var reader = new FlatReader<Order>(Csv("Id,Name,Amount\n1,Alice,9.99"), schema);
        var list = reader.Read().ToList();
        var record = Assert.Single(list);
        Assert.Equal(1, record.Id);
    }

    [Fact]
    public void Read_WithOnErrorCollect_CollectsErrors()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Collect };
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema(), opts);
        var list = reader.Read().ToList();
        var record = Assert.Single(list); // only the valid record
        Assert.Equal(1, record.Id);
        var error = Assert.Single(reader.Errors);
        Assert.Equal(ErrorCategory.Conversion, error.Category);
    }

    [Fact]
    public void Read_WithOnErrorSkip_SkipsBadRecords()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Skip };
        using var reader = new FlatReader<Order>(Csv("bad,Alice,9\n2,Bob,5"), OrderSchema(), opts);
        var list = reader.Read().ToList();
        var record = Assert.Single(list);
        Assert.Equal(2, record.Id);
    }

    [Fact]
    public void Read_WithOnErrorThrow_ThrowsOnBadRecord()
    {
        using var reader = new FlatReader<Order>(Csv("bad,Alice,9"), OrderSchema());
        Assert.Throws<FlatFlowException>((Action)(() => reader.Read().ToList()));
    }

    [Fact]
    public void ReadResults_YieldsSuccessAndError()
    {
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema());
        var results = reader.ReadResults().ToList();
        Assert.Equal(2, results.Count);
        Assert.True(results[0].IsSuccess);
        Assert.Equal(1, results[0].Value.Id);
        Assert.False(results[1].IsSuccess);
        Assert.NotNull(results[1].Error);
        Assert.Equal(ErrorCategory.Conversion, results[1].Error!.Category);
    }

    [Fact]
    public void ReadResults_ThrowsIfOnErrorAlsoSet()
    {
        var opts = new ReaderOptions { OnError = _ => ErrorAction.Skip };
        using var reader = new FlatReader<Order>(Csv("1,Alice,9"), OrderSchema(), opts);
        var ex = Assert.Throws<InvalidOperationException>(() => reader.ReadResults().ToList());
        Assert.Contains("OnError", ex.Message);
    }

    [Fact]
    public async Task ReadResultsAsync_YieldsSuccessAndError()
    {
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\nbad,Bob,0"), OrderSchema());
        var results = new List<FlatFlowResult<Order>>();
        await foreach (var r in reader.ReadResultsAsync())
            results.Add(r);
        Assert.Equal(2, results.Count);
        Assert.True(results[0].IsSuccess);
        Assert.False(results[1].IsSuccess);
    }

    [Fact]
    public async Task ReadAsync_YieldsTypedRecords()
    {
        using var reader = new FlatReader<Order>(Csv("1,Alice,9.99\n2,Bob,19.50"), OrderSchema());
        var list = new List<Order>();
        await foreach (var order in reader.ReadAsync())
            list.Add(order);
        Assert.Equal(2, list.Count);
        Assert.Equal(1, list[0].Id);
        Assert.Equal(2, list[1].Id);
    }

    // A hand-written generated reader (simulates what the source generator emits)
    private sealed class ManualOrderReader : FlatReaderBase<Order>
    {
        public ManualOrderReader(Stream stream, DelimitedSchema schema, ReaderOptions? options = null)
            : base(stream, schema, options) { }

        protected override Order Map(RawRecord record)
        {
            return new Order
            {
                Id     = new Int32Converter().Parse(record.GetField(0)),
                Name   = new StringConverter().Parse(record.GetField(1)),
                Amount = new DecimalConverter().Parse(record.GetField(2)),
            };
        }
    }

    [Fact]
    public void FlatReaderBase_GeneratedSubclass_Works()
    {
        using var reader = new ManualOrderReader(Csv("1,Alice,9.99"), OrderSchema());
        var list = reader.Read().ToList();
        var record = Assert.Single(list);
        Assert.Equal(1, record.Id);
        Assert.Equal("Alice", record.Name);
    }
}
