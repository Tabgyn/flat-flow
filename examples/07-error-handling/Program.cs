// Demonstrates three error-handling strategies for malformed rows:
//   1. Default (Throw)  — stops at the first bad row
//   2. Collect          — reads all rows, gathers errors in reader.Errors
//   3. ReadResults()    — yields FlatFlowResult<T> for both successes and failures
using FlatFlow;
using FlatFlow.Attributes;

// --- Strategy 1: Throw (default) ---
Console.WriteLine("=== Strategy 1: Throw (default) ===");
try
{
    using var r = new FlatReader<Order>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/bad-orders.csv")));
    foreach (var _ in r.Read()) { }
}
catch (FlatFlowException ex)
{
    Console.WriteLine($"Stopped at line {ex.Error?.LineNumber}: {ex.Error?.Message}");
}

// --- Strategy 2: Collect ---
Console.WriteLine("\n=== Strategy 2: Collect ===");
using var r2 = new FlatReader<Order>(
    File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/bad-orders.csv")),
    new ReaderOptions { OnError = _ => ErrorAction.Collect });
var good = r2.Read().ToList();
Console.WriteLine($"Read {good.Count} valid records, {r2.Errors.Count} errors:");
foreach (var err in r2.Errors)
    Console.WriteLine($"  Line {err.LineNumber}: {err.Message}");

// --- Strategy 3: ReadResults() ---
Console.WriteLine("\n=== Strategy 3: ReadResults() ===");
using var r3 = new FlatReader<Order>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/bad-orders.csv")));
foreach (var result in r3.ReadResults())
{
    if (result.IsSuccess)
        Console.WriteLine($"  OK  #{result.Value.Id} {result.Value.ProductName}");
    else
        Console.WriteLine($"  ERR line {result.Error!.LineNumber}: {result.Error.Message}");
}

[DelimitedRecord(',')]
[HasHeader]
class Order
{
    [Field(1)] public int Id { get; set; }
    [Field(2)] public string ProductName { get; set; } = "";
    [Field(3)] public int Quantity { get; set; }
    [Field(4)] public decimal UnitPrice { get; set; }
}
