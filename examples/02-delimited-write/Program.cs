// Demonstrates FlatWriter<T> with [DelimitedRecord], writing a list of objects to a CSV
// stream, and configuring WriterOptions newline style.
using System.Text;
using FlatFlow;
using FlatFlow.Attributes;

var orders = new List<Order>
{
    new() { Id = 1, ProductName = "Widget A",  Quantity = 10, UnitPrice = 2.50m  },
    new() { Id = 2, ProductName = "Gadget B",  Quantity = 5,  UnitPrice = 15.99m },
    new() { Id = 3, ProductName = "Doohickey", Quantity = 1,  UnitPrice = 99.00m },
};

// Write with LF line endings
using var ms = new MemoryStream();
using (var writer = new FlatWriter<Order>(ms, new WriterOptions { NewLine = NewLineStyle.Lf }))
    writer.Write(orders);

byte[] bytes = ms.ToArray();
string csv = Encoding.UTF8.GetString(bytes);
Console.WriteLine("CSV output (LF line endings):");
Console.WriteLine(csv);
Console.WriteLine($"Bytes written: {bytes.Length}");

[DelimitedRecord(',')]
class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string ProductName { get; set; } = "";
    [Field(3)] public int Quantity { get; set; }
    [Field(4)] public decimal UnitPrice { get; set; }
}
