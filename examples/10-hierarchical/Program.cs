// Demonstrates HierarchicalFlatReader and HierarchicalFlatWriter:
//   - FileLayout with cardinality rules (Required, Optional, Many)
//   - Aggregated read: reader.Read() → FileResult
//   - Streaming read: reader.ReadFlattened() → switch on FlatEntry<T>
//   - Writing a hierarchical file with HierarchicalFlatWriter
//   - Audit mode: LayoutOptions.AuditMode collects all errors instead of throwing
using FlatFlow;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

// --- Write a new hierarchical file to memory ---
Console.WriteLine("=== Writing ===");
using var ms = new MemoryStream();
using (var hw = new HierarchicalFlatWriter(ms, BuildLayout(), new WriterOptions { NewLine = NewLineStyle.Lf }))
    hw.Write(w =>
    {
        w.Write(new FileHeader   { Type = "H", ProcessType = "PAYROLL", Date = "2026-01-15", Company = "ACME Corp" });
        w.BeginGroup();
            w.Write(new BatchHeader   { Type = "B", BatchId = "001", Description = "January Payroll" });
            w.Write(new PaymentDetail { Type = "D", EmployeeId = 1001, Name = "Alice Smith", Amount = 5000.00m });
            w.Write(new PaymentDetail { Type = "D", EmployeeId = 1002, Name = "Bob Jones",   Amount = 4500.00m });
            w.Write(new BatchTrailer  { Type = "E", BatchId = "001", RecordCount = 2 });
        w.EndGroup();
        w.BeginGroup();
            w.Write(new BatchHeader   { Type = "B", BatchId = "002", Description = "Bonus Run" });
            w.Write(new PaymentDetail { Type = "D", EmployeeId = 1003, Name = "Carol White", Amount = 1500.00m });
            w.Write(new BatchTrailer  { Type = "E", BatchId = "002", RecordCount = 1 });
        w.EndGroup();
        w.Write(new FileTrailer { Type = "T", BatchCount = 2, TotalRecords = 3 });
    });
Console.WriteLine($"Written {ms.Length} bytes.");

// --- Aggregated read ---
Console.WriteLine("\n=== Aggregated Read (reader.Read()) ===");
ms.Position = 0;
using var aggReader = new HierarchicalFlatReader(ms, BuildLayout());
var result = aggReader.Read();
var header  = result.Get<FileHeader>();
var trailer = result.Get<FileTrailer>();
Console.WriteLine($"File: {header?.ProcessType}  dated {header?.Date}  company {header?.Company}");
foreach (var group in result.Groups)
{
    var bh = group.Get<BatchHeader>();
    Console.WriteLine($"\n  Batch {bh?.BatchId}: {bh?.Description}");
    foreach (var d in group.GetMany<PaymentDetail>())
        Console.WriteLine($"    {d.EmployeeId}  {d.Name,-12}  {d.Amount:C}");
}
Console.WriteLine($"\nTrailer: {trailer?.BatchCount} batches, {trailer?.TotalRecords} total records");

// --- Streaming read ---
Console.WriteLine("\n=== Streaming Read (reader.ReadFlattened()) ===");
ms.Position = 0;
using var streamReader = new HierarchicalFlatReader(ms, BuildLayout());
foreach (var entry in streamReader.ReadFlattened())
{
    switch (entry)
    {
        case FlatEntry<FileHeader>    h: Console.WriteLine($"[Header]  {h.Record.ProcessType}"); break;
        case FlatEntry<BatchHeader>   b: Console.WriteLine($"[Batch]   {b.Record.BatchId}"); break;
        case FlatEntry<PaymentDetail> d: Console.WriteLine($"[Detail]  {d.Record.EmployeeId}: {d.Record.Name}"); break;
        case FlatEntry<BatchTrailer>  e: Console.WriteLine($"[Trailer] batch {e.Record.BatchId}, count={e.Record.RecordCount}"); break;
        case FlatEntry<FileTrailer>   t: Console.WriteLine($"[EOF]     {t.Record.BatchCount} batches"); break;
    }
}

// --- Read from static data file ---
Console.WriteLine("\n=== Reading data/file.txt ===");
using var fileReader = new HierarchicalFlatReader(File.OpenRead(Path.Combine(AppContext.BaseDirectory, "data/file.txt")), BuildLayout());
var fileResult = fileReader.Read();
Console.WriteLine($"{fileResult.Groups.Count} groups, errors: {fileResult.HasErrors}");

// --- Audit mode ---
Console.WriteLine("\n=== Audit Mode ===");
var badCsv = "H,PAYROLL,2026-01-15,ACME\nD,9999,Unknown,oops\nT,0,1\n";
using var badStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(badCsv));
using var auditReader = new HierarchicalFlatReader(badStream, BuildLayout(), LayoutOptions.AuditMode);
var auditResult = auditReader.Read();
Console.WriteLine($"Audit errors: {auditResult.Errors.Count}");
foreach (var err in auditResult.Errors)
    Console.WriteLine($"  [{err.Category}] line {err.LineNumber}: {err.Message}");

static FileLayoutDefinition BuildLayout() =>
    FileLayout.Define()
        .Record<FileHeader>(r => r
            .Required()
            .IdentifiedBy(line => line.Length > 0 && line[0] == 'H'))
        .Group(g => g
            .Many()
            .Record<BatchHeader>(r => r
                .Required()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'B'))
            .Record<PaymentDetail>(r => r
                .Required().Many()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'D'))
            .Record<BatchTrailer>(r => r
                .Required()
                .IdentifiedBy(line => line.Length > 0 && line[0] == 'E')))
        .Record<FileTrailer>(r => r
            .Required()
            .IdentifiedBy(line => line.Length > 0 && line[0] == 'T'))
        .Build();

[DelimitedRecord(',')]
class FileHeader
{
    [Field(1)] public string Type { get; set; } = "";
    [Field(2)] public string ProcessType { get; set; } = "";
    [Field(3)] public string Date { get; set; } = "";
    [Field(4)] public string Company { get; set; } = "";
}

[DelimitedRecord(',')]
class BatchHeader
{
    [Field(1)] public string Type { get; set; } = "";
    [Field(2)] public string BatchId { get; set; } = "";
    [Field(3)] public string Description { get; set; } = "";
}

[DelimitedRecord(',')]
class PaymentDetail
{
    [Field(1)] public string Type { get; set; } = "";
    [Field(2)] public int EmployeeId { get; set; }
    [Field(3)] public string Name { get; set; } = "";
    [Field(4)] public decimal Amount { get; set; }
}

[DelimitedRecord(',')]
class BatchTrailer
{
    [Field(1)] public string Type { get; set; } = "";
    [Field(2)] public string BatchId { get; set; } = "";
    [Field(3)] public int RecordCount { get; set; }
}

[DelimitedRecord(',')]
class FileTrailer
{
    [Field(1)] public string Type { get; set; } = "";
    [Field(2)] public int BatchCount { get; set; }
    [Field(3)] public int TotalRecords { get; set; }
}
