// Demonstrates a real-world CNAB 240 fixed-length banking file using
// HierarchicalFlatWriter and HierarchicalFlatReader.
// Writes a file with two lots (each with SegmentA records), then reads it back
// (aggregated reader.Read()) to confirm round-trip fidelity.
using FlatFlow;
using FlatFlow.Attributes;
using FlatFlow.Hierarchical;

// ── Write ─────────────────────────────────────────────────────────────────────

Console.WriteLine("Writing CNAB 240 file...");
using var ms = new MemoryStream();
using (var hw = new HierarchicalFlatWriter(ms, BuildLayout(), new WriterOptions { NewLine = NewLineStyle.Lf }))
    hw.Write(w =>
    {
        w.Write(new Cnab240FileHeader { BankCode = "341", CompanyId = "12345678000195", CompanyName = "ACME LTDA", BankName = "ITAU UNIBANCO SA", FileDate = "18042026", FileTime = "093000" });

        // Lot 1 — two payments
        w.BeginGroup();
            w.Write(new Cnab240LoteHeader  { BankCode = "341", LotNumber = "0001", CompanyId = "12345678000195", CompanyName = "ACME LTDA" });
            w.Write(new Cnab240SegmentA    { BankCode = "341", LotNumber = "0001", SequentialNumber = "00001", RecipientBankCode = "237", RecipientAccount = "12345-6             ", RecipientName = "Alice Smith", Amount = 500000L });
            w.Write(new Cnab240SegmentA    { BankCode = "341", LotNumber = "0001", SequentialNumber = "00002", RecipientBankCode = "033", RecipientAccount = "98765-4             ", RecipientName = "Bob Jones",   Amount = 450000L });
            w.Write(new Cnab240LoteTrailer { BankCode = "341", LotNumber = "0001", RecordCount = 4 });
        w.EndGroup();

        // Lot 2 — one payment
        w.BeginGroup();
            w.Write(new Cnab240LoteHeader  { BankCode = "341", LotNumber = "0002", CompanyId = "12345678000195", CompanyName = "ACME LTDA" });
            w.Write(new Cnab240SegmentA    { BankCode = "341", LotNumber = "0002", SequentialNumber = "00001", RecipientBankCode = "104", RecipientAccount = "55555-0             ", RecipientName = "Carol White", Amount = 150000L });
            w.Write(new Cnab240LoteTrailer { BankCode = "341", LotNumber = "0002", RecordCount = 3 });
        w.EndGroup();

        w.Write(new Cnab240FileTrailer { BankCode = "341", LotCount = 2, RecordCount = 10 });
    });

Console.WriteLine($"Written {ms.Length} bytes ({ms.Length / 241} records × 241 bytes each including LF).");
Console.WriteLine();

// Save sample.rem for reference (write to project data/ dir, not the bin output dir)
var projectDataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../data"));
File.WriteAllBytes(Path.Combine(projectDataDir, "sample.rem"), ms.ToArray());
Console.WriteLine("Saved to data/sample.rem.");
Console.WriteLine();

// ── Read back ─────────────────────────────────────────────────────────────────

Console.WriteLine("Reading back with aggregated reader.Read():");
ms.Position = 0;
using var reader = new HierarchicalFlatReader(ms, BuildLayout());
var fileResult = reader.Read();

var fh = fileResult.Get<Cnab240FileHeader>();
Console.WriteLine($"  FileHeader: bank={fh?.BankCode}  company={fh?.CompanyName?.TrimEnd()}  date={fh?.FileDate}");

int groupIdx = 0;
foreach (var group in fileResult.Groups)
{
    groupIdx++;
    var lh = group.Get<Cnab240LoteHeader>();
    Console.WriteLine($"\n  Lot {groupIdx} (LoteHeader lot={lh?.LotNumber}):");
    foreach (var seg in group.GetMany<Cnab240SegmentA>())
        Console.WriteLine($"    SegmentA: {seg.RecipientName?.TrimEnd(),-15}  bank={seg.RecipientBankCode}  amount={seg.Amount / 100m:C}");
    var lt = group.Get<Cnab240LoteTrailer>();
    Console.WriteLine($"    LoteTrailer: recordCount={lt?.RecordCount}");
}

var ft = fileResult.Get<Cnab240FileTrailer>();
Console.WriteLine($"\n  FileTrailer: lots={ft?.LotCount}  totalRecords={ft?.RecordCount}");
Console.WriteLine($"\nErrors: {fileResult.HasErrors} ({fileResult.Errors.Count})");

static FileLayoutDefinition BuildLayout() =>
    FileLayout.Define()
        .Record<Cnab240FileHeader>(r => r
            .Required()
            .IdentifiedBy(line => line.Length >= 8 && line[7] == '0'))
        .Group(g => g
            .Many()
            .Record<Cnab240LoteHeader>(r => r
                .Required()
                .IdentifiedBy(line => line.Length >= 8 && line[7] == '1'))
            .Record<Cnab240SegmentA>(r => r
                .Required().Many()
                .IdentifiedBy(line => line.Length >= 14 && line[7] == '3' && line[13] == 'A'))
            .Record<Cnab240LoteTrailer>(r => r
                .Required()
                .IdentifiedBy(line => line.Length >= 8 && line[7] == '5')))
        .Record<Cnab240FileTrailer>(r => r
            .Required()
            .IdentifiedBy(line => line.Length >= 8 && line[7] == '9'))
        .Build();

// ── Record type definitions ───────────────────────────────────────────────────

[FixedLengthRecord]
class Cnab240FileHeader
{
    [Field(1,  Width = 3)]                                                 public string BankCode         { get; set; } = "";
    [Field(2,  Width = 4,  Align = RecordAlignment.Right, Padding = '0')] public string LotCode          { get; set; } = "0000";
    [Field(3,  Width = 1)]                                                 public string RecordType       { get; set; } = "0";
    [Field(4,  Width = 9)]                                                 public string Reserved1        { get; set; } = new string(' ', 9);
    [Field(5,  Width = 3)]                                                 public string LayoutVersion    { get; set; } = "089";
    [Field(6,  Width = 1)]                                                 public string Reserved2        { get; set; } = " ";
    [Field(7,  Width = 14, Align = RecordAlignment.Right, Padding = '0')] public string CompanyId        { get; set; } = "";
    [Field(8,  Width = 30)]                                                public string CompanyName      { get; set; } = "";
    [Field(9,  Width = 30)]                                                public string BankName         { get; set; } = "";
    [Field(10, Width = 10)]                                                public string Filler3          { get; set; } = new string(' ', 10);
    [Field(11, Width = 8)]                                                 public string FileDate         { get; set; } = "";
    [Field(12, Width = 6)]                                                 public string FileTime         { get; set; } = "";
    [Field(13, Width = 6,  Align = RecordAlignment.Right, Padding = '0')] public string SequentialNumber { get; set; } = "000001";
    [Field(14, Width = 115)]                                               public string Filler4          { get; set; } = new string(' ', 115);
}

[FixedLengthRecord]
class Cnab240LoteHeader
{
    [Field(1,  Width = 3)]                                                 public string BankCode       { get; set; } = "";
    [Field(2,  Width = 4,  Align = RecordAlignment.Right, Padding = '0')] public string LotNumber      { get; set; } = "";
    [Field(3,  Width = 1)]                                                 public string RecordType     { get; set; } = "1";
    [Field(4,  Width = 1)]                                                 public string OperationType  { get; set; } = "C";
    [Field(5,  Width = 2)]                                                 public string ServiceType    { get; set; } = "20";
    [Field(6,  Width = 2)]                                                 public string Filler1        { get; set; } = "  ";
    [Field(7,  Width = 3)]                                                 public string LayoutVersion  { get; set; } = "030";
    [Field(8,  Width = 1)]                                                 public string Filler2        { get; set; } = " ";
    [Field(9,  Width = 14, Align = RecordAlignment.Right, Padding = '0')] public string CompanyId      { get; set; } = "";
    [Field(10, Width = 30)]                                                public string CompanyName    { get; set; } = "";
    [Field(11, Width = 40)]                                                public string Filler3        { get; set; } = new string(' ', 40);
    [Field(12, Width = 6,  Align = RecordAlignment.Right, Padding = '0')] public string RecordCount    { get; set; } = "000000";
    [Field(13, Width = 133)]                                               public string Filler4        { get; set; } = new string(' ', 133);
}

[FixedLengthRecord]
class Cnab240SegmentA
{
    [Field(1,  Width = 3)]                                                 public string BankCode            { get; set; } = "";
    [Field(2,  Width = 4,  Align = RecordAlignment.Right, Padding = '0')] public string LotNumber           { get; set; } = "";
    [Field(3,  Width = 1)]                                                 public string RecordType          { get; set; } = "3";
    [Field(4,  Width = 5,  Align = RecordAlignment.Right, Padding = '0')] public string SequentialNumber    { get; set; } = "";
    [Field(5,  Width = 1)]                                                 public string SegmentCode         { get; set; } = "A";
    [Field(6,  Width = 2)]                                                 public string Filler1             { get; set; } = "  ";
    [Field(7,  Width = 3)]                                                 public string RecipientBankCode   { get; set; } = "";
    [Field(8,  Width = 5)]                                                 public string Filler2             { get; set; } = "     ";
    [Field(9,  Width = 20)]                                                public string RecipientAccount    { get; set; } = "";
    [Field(10, Width = 30)]                                                public string RecipientName       { get; set; } = "";
    [Field(11, Width = 10)]                                                public string Filler3             { get; set; } = new string(' ', 10);
    [Field(12, Width = 15, Align = RecordAlignment.Right, Padding = '0')] public long   Amount              { get; set; }
    [Field(13, Width = 141)]                                               public string Filler4             { get; set; } = new string(' ', 141);
}

[FixedLengthRecord]
class Cnab240LoteTrailer
{
    [Field(1, Width = 3)]                                                  public string BankCode    { get; set; } = "";
    [Field(2, Width = 4,  Align = RecordAlignment.Right, Padding = '0')]  public string LotNumber   { get; set; } = "";
    [Field(3, Width = 1)]                                                  public string RecordType  { get; set; } = "5";
    [Field(4, Width = 9)]                                                  public string Filler1     { get; set; } = new string(' ', 9);
    [Field(5, Width = 6,  Align = RecordAlignment.Right, Padding = '0')]  public int    RecordCount { get; set; }
    [Field(6, Width = 217)]                                                public string Filler2     { get; set; } = new string(' ', 217);
}

[FixedLengthRecord]
class Cnab240FileTrailer
{
    [Field(1, Width = 3)]                                                  public string BankCode    { get; set; } = "";
    [Field(2, Width = 4,  Align = RecordAlignment.Right, Padding = '0')]  public string LotCode     { get; set; } = "9999";
    [Field(3, Width = 1)]                                                  public string RecordType  { get; set; } = "9";
    [Field(4, Width = 9)]                                                  public string Filler1     { get; set; } = new string(' ', 9);
    [Field(5, Width = 6,  Align = RecordAlignment.Right, Padding = '0')]  public int    LotCount    { get; set; }
    [Field(6, Width = 6,  Align = RecordAlignment.Right, Padding = '0')]  public int    RecordCount { get; set; }
    [Field(7, Width = 211)]                                                public string Filler2     { get; set; } = new string(' ', 211);
}
