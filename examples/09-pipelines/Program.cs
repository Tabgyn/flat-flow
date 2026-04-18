// Demonstrates PipelineFlatReader<T> and PipelineFlatWriter<T> using System.IO.Pipelines.
// Suitable for high-throughput server scenarios: the pipe avoids buffer copies between
// the network/disk layer and the parser.
using FlatFlow;
using FlatFlow.Attributes;
using FlatFlow.Pipelines;
using System.IO.Pipelines;

// PipelineFlatWriter requires an explicit schema
var schema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
    .AddField<int>("Id")
    .AddField<string>("ProductName")
    .AddField<int>("Quantity")
    .AddField<decimal>("UnitPrice")
    .Build();

var orders = new List<Order>
{
    new() { Id = 1, ProductName = "Widget A",  Quantity = 10, UnitPrice = 2.50m  },
    new() { Id = 2, ProductName = "Gadget B",  Quantity = 5,  UnitPrice = 15.99m },
    new() { Id = 3, ProductName = "Doohickey", Quantity = 1,  UnitPrice = 99.00m },
};

// Write orders into a Pipe
var pipe = new Pipe();
using (var pipeWriter = new PipelineFlatWriter<Order>(pipe.Writer, schema))
    await pipeWriter.WriteAsync(orders);
pipe.Writer.Complete();

// Read results back from the Pipe asynchronously
// Use an explicit schema without HasHeader — the writer does not emit a header row
var readerSchema = DelimitedSchema.Define(o => o.Delimiter(','))
    .AddField<int>("Id")
    .AddField<string>("ProductName")
    .AddField<int>("Quantity")
    .AddField<decimal>("UnitPrice")
    .Build();

Console.WriteLine("Reading orders via PipelineFlatReader<Order>:");
using var pipeReader = new PipelineFlatReader<Order>(pipe.Reader, readerSchema);
await foreach (var result in pipeReader.ReadResultsAsync())
{
    if (result.IsSuccess)
        Console.WriteLine($"  {result.Value.Id}: {result.Value.ProductName,-15} x{result.Value.Quantity} @ {result.Value.UnitPrice:C}");
    else
        Console.WriteLine($"  Error: {result.Error!.Message}");
}

// Also demonstrate reading the static file via pipeline
Console.WriteLine("\nReading orders.csv via pipeline:");
using var fileStream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/orders.csv"));
var filePipe = PipeReader.Create(fileStream);
using var fileReader = new PipelineFlatReader<Order>(filePipe);
await foreach (var order in fileReader.ReadAsync())
    Console.WriteLine($"  {order.Id}: {order.ProductName}");

[DelimitedRecord(',')]
[HasHeader]
class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string ProductName { get; set; } = "";
    [Field(3)] public int Quantity { get; set; }
    [Field(4)] public decimal UnitPrice { get; set; }
}
