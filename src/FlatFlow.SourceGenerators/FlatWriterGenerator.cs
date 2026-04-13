using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FlatFlow.SourceGenerators;

[Generator]
public sealed class FlatWriterGenerator : IIncrementalGenerator
{
    private const string GenerateFlatWriterAttr = "FlatFlow.Attributes.GenerateFlatWriterAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var candidates = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                GenerateFlatWriterAttr,
                predicate: static (node, _) => node is ClassDeclarationSyntax,
                transform: static (ctx, _) => ctx.TargetSymbol as INamedTypeSymbol)
            .Where(static sym => sym is not null);

        context.RegisterSourceOutput(candidates, static (ctx, typeSymbol) =>
        {
            if (typeSymbol is null) return;
            var schema = SchemaExtractor.TryExtract(typeSymbol, ctx);
            if (schema is null) return;

            string source = FlatWriterEmitter.Emit(schema);
            ctx.AddSource($"{typeSymbol.Name}FlatWriter.g.cs", source);
        });
    }
}
