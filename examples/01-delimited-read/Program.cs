// Demonstrates FlatReader<T> with [DelimitedRecord], [HasHeader], and a sync Read() loop.
using FlatFlow;
using FlatFlow.Attributes;

using var reader = new FlatReader<Order>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/orders.csv")));

Console.WriteLine($"{"Id",-4} {"Product",-15} {"Qty",4} {"Unit Price",12}");
Console.WriteLine(new string('-', 38));
foreach (var order in reader.Read())
    Console.WriteLine($"{order.Id,-4} {order.ProductName,-15} {order.Quantity,4} {order.UnitPrice,12:C}");

[DelimitedRecord(',')]
[HasHeader]
class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string ProductName { get; set; } = "";
    [Field(3)] public int Quantity { get; set; }
    [Field(4)] public decimal UnitPrice { get; set; }
}
