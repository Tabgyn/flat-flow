// Demonstrates FlatWriter<T> with [FixedLengthRecord], showing padding, alignment,
// and TruncationPolicy (Silent truncates long values; Throw raises an exception).
using System.Text;
using FlatFlow;
using FlatFlow.Attributes;

var products = new List<Product>
{
    new() { Id = 1, Name = "Widget A",          Price = 9.99m   },
    new() { Id = 2, Name = "Premium Gadget XL", Price = 49.99m  },
    new() { Id = 3, Name = "Deluxe Widget Pro Edition", Price = 299.99m }, // 25 chars — exceeds Width=20
};

// TruncationPolicy.Silent: truncates the Name field to 20 chars without throwing
using var ms = new MemoryStream();
using (var writer = new FlatWriter<Product>(ms, new WriterOptions
{
    NewLine = NewLineStyle.Lf,
    FieldTruncation = TruncationPolicy.Silent,
}))
    writer.Write(products);

Console.WriteLine("TruncationPolicy.Silent — Name truncated to 20 chars:");
Console.WriteLine(Encoding.UTF8.GetString(ms.ToArray()));

// TruncationPolicy.Throw (default): throws FlatFlowException for the long name
try
{
    using var ms2 = new MemoryStream();
    using var thrower = new FlatWriter<Product>(ms2);
    thrower.Write([new Product { Id = 99, Name = "This name is way too long!", Price = 1m }]);
}
catch (FlatFlowException ex)
{
    Console.WriteLine($"TruncationPolicy.Throw caught: {ex.Message}");
}

[FixedLengthRecord]
class Product
{
    [Field(1, Width = 5, Align = RecordAlignment.Right, Padding = '0')]
    public int Id { get; set; }

    [Field(2, Width = 20)]
    public string Name { get; set; } = "";

    [Field(3, Width = 10, Align = RecordAlignment.Right)]
    public decimal Price { get; set; }
}
