// Demonstrates [GenerateFlatReader] and [GenerateFlatWriter]. The build emits
// OrderFlatReader and OrderFlatWriter at compile time — AOT-safe, zero-reflection.
// Behaviour is identical to the reflection-based FlatReader<Order>, but without
// any runtime type inspection.
using FlatFlow;
using FlatFlow.Attributes;

// Use the source-generated reader
using var reader = new OrderFlatReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/orders.csv")));
var orders = reader.Read().ToList();

Console.WriteLine($"Read {orders.Count} orders with source-generated OrderFlatReader:");
foreach (var o in orders)
    Console.WriteLine($"  {o.Id}: {o.ProductName,-15} x{o.Quantity} @ {o.UnitPrice:C}");

// Round-trip: write back with the source-generated writer
using var ms = new MemoryStream();
using (var writer = new OrderFlatWriter(ms))
    writer.Write(orders);

Console.WriteLine($"\nRound-trip via OrderFlatWriter: {orders.Count} records, {ms.ToArray().Length} bytes.");

[DelimitedRecord(',')]
[HasHeader]
[GenerateFlatReader]
[GenerateFlatWriter]
public partial class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string ProductName { get; set; } = "";
    [Field(3)] public int Quantity { get; set; }
    [Field(4)] public decimal UnitPrice { get; set; }
}
