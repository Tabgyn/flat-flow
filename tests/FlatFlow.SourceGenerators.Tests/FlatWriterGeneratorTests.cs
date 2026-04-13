using Microsoft.CodeAnalysis.CSharp;

namespace FlatFlow.SourceGenerators.Tests;

public class FlatWriterGeneratorTests
{
    [Fact]
    public void Generator_EmitsWriterForDelimitedType()
    {
        var source = """
            using FlatFlow.Attributes;
            [DelimitedRecord(',')]
            [GenerateFlatWriter]
            public partial class Order
            {
                [Field(1)] public int Id { get; set; }
                [Field(2)] public string Name { get; set; } = "";
            }
            """;

        var compilation = CompilationFactory.Create(source);
        var driver = CSharpGeneratorDriver.Create(new FlatWriterGenerator())
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Empty(results.Diagnostics);
        var generatedTree = Assert.Single(results.GeneratedTrees);

        var generatedSource = generatedTree.ToString();
        Assert.Contains("class OrderFlatWriter", generatedSource);
        Assert.Contains(": global::FlatFlow.FlatWriterBase<Order>", generatedSource);
        Assert.Contains("instance.Id", generatedSource);
        Assert.Contains("instance.Name", generatedSource);
    }

    [Fact]
    public void Generator_EmitsDiagnosticForMissingRecordAttribute()
    {
        var source = """
            using FlatFlow.Attributes;
            [GenerateFlatWriter]
            public partial class Bare
            {
                [Field(1)] public int Id { get; set; }
            }
            """;

        var compilation = CompilationFactory.Create(source);
        var driver = CSharpGeneratorDriver.Create(new FlatWriterGenerator())
            .RunGenerators(compilation);

        var results = driver.GetRunResult();
        Assert.Single(results.Diagnostics, d => d.Id == "FF0001");
        Assert.Empty(results.GeneratedTrees);
    }
}
