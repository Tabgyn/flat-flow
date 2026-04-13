using Microsoft.CodeAnalysis.CSharp;

namespace FlatFlow.SourceGenerators.Tests;

public class FlatReaderGeneratorTests
{
    [Fact]
    public void Generator_EmitsReaderForDelimitedType()
    {
        var source = """
            using FlatFlow.Attributes;
            [DelimitedRecord(',')]
            [GenerateFlatReader]
            public partial class Order
            {
                [Field(1)] public int Id { get; set; }
                [Field(2)] public string Name { get; set; } = "";
            }
            """;

        var compilation = CompilationFactory.Create(source);
        var driver = CSharpGeneratorDriver.Create(new FlatReaderGenerator())
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Empty(results.Diagnostics);
        var generatedTree = Assert.Single(results.GeneratedTrees);

        var generatedSource = generatedTree.ToString();
        Assert.Contains("class OrderFlatReader", generatedSource);
        Assert.Contains(": global::FlatFlow.FlatReaderBase<Order>", generatedSource);
        Assert.Contains("obj.Id =", generatedSource);
        Assert.Contains("obj.Name =", generatedSource);
    }

    [Fact]
    public void Generator_EmitsDiagnosticForMissingRecordAttribute()
    {
        var source = """
            using FlatFlow.Attributes;
            [GenerateFlatReader]
            public partial class Bare
            {
                [Field(1)] public int Id { get; set; }
            }
            """;

        var compilation = CompilationFactory.Create(source);
        var driver = CSharpGeneratorDriver.Create(new FlatReaderGenerator())
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Single(results.Diagnostics, d => d.Id == "FF0001");
        Assert.Empty(results.GeneratedTrees);
    }
}
