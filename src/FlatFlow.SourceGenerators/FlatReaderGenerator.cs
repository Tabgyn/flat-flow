using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlatFlow.SourceGenerators;

[Generator]
public sealed class FlatReaderGenerator : IIncrementalGenerator
{
    private const string GenerateFlatReaderAttr = "FlatFlow.Attributes.GenerateFlatReaderAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenerateFlatReaderAttr,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => ctx.TargetSymbol as INamedTypeSymbol)
            .Where(static sym => sym is not null);

        context.RegisterSourceOutput(candidates, static (ctx, typeSymbol) =>
        {
            if (typeSymbol is null) return;
            var schema = SchemaExtractor.TryExtract(typeSymbol, ctx);
            if (schema is null) return;

            string source = FlatReaderEmitter.Emit(schema);
            ctx.AddSource($"{typeSymbol.Name}FlatReader.g.cs", source);
        });
    }
}
