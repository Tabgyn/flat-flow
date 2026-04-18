// Demonstrates FlatReader<T> with [FixedLengthRecord], width, alignment, and padding
// attributes on a Transaction model, and a sync read loop.
using FlatFlow;
using FlatFlow.Attributes;

using var reader = new FlatReader<Transaction>(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/transactions.txt")));

Console.WriteLine($"{"Id",5}  {"Description",-25} {"Amount",10}  Date");
Console.WriteLine(new string('-', 52));
foreach (var tx in reader.Read())
    Console.WriteLine($"{tx.Id,5}  {tx.Description.TrimEnd(),-25} {tx.Amount,10:C}  {tx.Date}");

[FixedLengthRecord]
class Transaction
{
    [Field(1, Width = 5, Align = RecordAlignment.Right, Padding = '0')]
    public int Id { get; set; }

    [Field(2, Width = 25)]
    public string Description { get; set; } = "";

    [Field(3, Width = 10, Align = RecordAlignment.Right)]
    public decimal Amount { get; set; }

    [Field(4, Width = 8)]
    public string Date { get; set; } = "";
}
