// Demonstrates RawFlatReader: span-based zero-allocation field access. Fields are
// returned as ReadOnlySpan<char> slices of the internal buffer — no intermediate
// string allocations during parsing.
using System.Globalization;
using FlatFlow;

var schema = DelimitedSchema.Define(o => o.Delimiter(','))
    .AddField<string>("Id")
    .AddField<string>("Name")
    .AddField<string>("Amount")
    .Build();

using var reader = new RawFlatReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/raw.csv")), schema);

decimal total = 0m;
Console.WriteLine($"{"Id",4}  {"Name",-10}  {"Amount",10}");
Console.WriteLine(new string('-', 30));

foreach (var record in reader.Read())
{
    ReadOnlySpan<char> idSpan     = record.GetField(0);
    ReadOnlySpan<char> nameSpan   = record.GetField(1);
    ReadOnlySpan<char> amountSpan = record.GetField(2);

    int     id     = int.Parse(idSpan, CultureInfo.InvariantCulture);
    decimal amount = decimal.Parse(amountSpan, CultureInfo.InvariantCulture);
    total += amount;

    Console.WriteLine($"{id,4}  {nameSpan.ToString(),-10}  {amount,10:C}");
}

Console.WriteLine(new string('-', 30));
Console.WriteLine($"{"Total",-16}  {total,10:C}");
