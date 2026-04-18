// Demonstrates DelimitedSchema.Define() and FixedLengthSchema.Define() — schemas built
// programmatically without attributes. Useful when the type cannot be annotated (e.g.,
// third-party types or DTOs). The same Product type is mapped two ways.
using System.Text;
using FlatFlow;

// --- Read from CSV using a DelimitedSchema ---
var csvSchema = DelimitedSchema.Define(o => o.Delimiter(',').HasHeader())
    .AddField<int>("Id")
    .AddField<string>("Name")
    .AddField<decimal>("Price")
    .Build();

using var csvReader = new FlatReader<Product>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/products.csv")), csvSchema);
var products = csvReader.Read().ToList();

Console.WriteLine($"Read {products.Count} products from CSV:");
foreach (var p in products)
    Console.WriteLine($"  [{p.Id}] {p.Name,-20} {p.Price:C}");

// --- Write as fixed-length using a FixedLengthSchema ---
var fixedSchema = FixedLengthSchema.Define()
    .AddField<int>("Id",    f => f.Width(5).AlignRight().Pad('0'))
    .AddField<string>("Name",  f => f.Width(20).AlignLeft().Pad(' '))
    .AddField<decimal>("Price", f => f.Width(10).AlignRight().Pad(' '))
    .Build();

using var ms = new MemoryStream();
using (var fixedWriter = new FlatWriter<Product>(ms, fixedSchema, new WriterOptions { NewLine = NewLineStyle.Lf }))
    fixedWriter.Write(products);

Console.WriteLine("\nSame data as fixed-length (Id:5 | Name:20 | Price:10):");
Console.Write(Encoding.UTF8.GetString(ms.ToArray()));

class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
}
