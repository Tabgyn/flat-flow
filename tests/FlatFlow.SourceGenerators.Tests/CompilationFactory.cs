using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FlatFlow.SourceGenerators.Tests;

internal static class CompilationFactory
{
    internal static Compilation Create(string source)
    {
        var refs = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .ToList();

        refs.Add(MetadataReference.CreateFromFile(typeof(FlatFlow.Attributes.DelimitedRecordAttribute).Assembly.Location));
        refs.Add(MetadataReference.CreateFromFile(typeof(FlatFlow.FlatReader<>).Assembly.Location));

        return CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: new[] { CSharpSyntaxTree.ParseText(source) },
            references: refs,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }
}
