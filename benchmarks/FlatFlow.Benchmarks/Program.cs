using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using FlatFlow;

var artifactsPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "artifacts"));
var config = BenchmarkDotNet.Configs.ManualConfig
    .Create(BenchmarkDotNet.Configs.DefaultConfig.Instance)
    .WithArtifactsPath(artifactsPath);

BenchmarkRunner.Run<ReadBenchmarks>(config);

[MemoryDiagnoser]
public class ReadBenchmarks
{
    private byte[] _csvBytes = Array.Empty<byte>();

    private static DelimitedSchema Schema => DelimitedSchema.Define(o => o.Delimiter(','))
        .AddField<int>("Id")
        .AddField<string>("Name")
        .AddField<decimal>("Amount")
        .Build();

    [GlobalSetup]
    public void Setup()
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 1; i <= 10_000; i++)
            sb.AppendLine($"{i},Name{i},{i * 0.99m:F2}");
        _csvBytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Benchmark(Baseline = true)]
    public int CsvHelper_Raw_Read()
    {
        using var reader    = new System.IO.StreamReader(new System.IO.MemoryStream(_csvBytes));
        using var csvReader = new CsvHelper.CsvReader(reader,
            new CsvHelper.Configuration.CsvConfiguration(System.Globalization.CultureInfo.InvariantCulture)
            { HasHeaderRecord = false });
        int count = 0;
        while (csvReader.Read()) count++;
        return count;
    }

    [Benchmark]
    public int CsvHelper_Typed_Read()
    {
        using var reader    = new System.IO.StreamReader(new System.IO.MemoryStream(_csvBytes));
        using var csvReader = new CsvHelper.CsvReader(reader,
            new CsvHelper.Configuration.CsvConfiguration(System.Globalization.CultureInfo.InvariantCulture)
            { HasHeaderRecord = false });
        int count = 0;
        while (csvReader.Read())
        {
            _ = csvReader.GetRecord<Order>();
            count++;
        }
        return count;
    }

    [Benchmark]
    public int FlatFlow_Raw_Read()
    {
        using var raw = new RawFlatReader(new System.IO.MemoryStream(_csvBytes), Schema);
        int count = 0;
        foreach (var _ in raw.Read()) count++;
        return count;
    }

    [Benchmark]
    public int FlatFlow_Typed_Read()
    {
        using var reader = new FlatReader<Order>(new System.IO.MemoryStream(_csvBytes), Schema);
        int count = 0;
        foreach (var _ in reader.Read()) count++;
        return count;
    }

    [Benchmark]
    public async Task<int> FlatFlow_Pipelines_ReadAsync()
    {
        var pipe = System.IO.Pipelines.PipeReader.Create(new System.IO.MemoryStream(_csvBytes));
        using var reader = new FlatFlow.Pipelines.PipelineFlatReader<Order>(pipe, Schema);
        int count = 0;
        await foreach (var _ in reader.ReadAsync()) count++;
        return count;
    }

    public sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal Amount { get; set; }
    }
}
