using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Shmuelie.Dsc.SchemaGen;

[Generator(LanguageNames.CSharp)]
public sealed class DscSchemaGenerator : IIncrementalGenerator
{
    private const string DirectAttributeName = "Shmuelie.Dsc.Json.DscResourceSchemaAttribute";
    private const string ContextAttributeName = "Shmuelie.Dsc.Json.DscSchemaForAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<DirectSchemaTarget> directTargets = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                DirectAttributeName,
                predicate: static (_, _) => true,
                transform: ExtractDirectTarget)
            .Where(static t => t is not null)!;

        context.RegisterSourceOutput(directTargets, EmitDirectTarget);

        IncrementalValuesProvider<ContextSchemaTarget> contextTargets = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                ContextAttributeName,
                predicate: static (_, _) => true,
                transform: ExtractContextTarget)
            .Where(static t => t is not null)!;

        context.RegisterSourceOutput(contextTargets, EmitContextTarget);
    }

    private static DirectSchemaTarget? ExtractDirectTarget(GeneratorAttributeSyntaxContext ctx, CancellationToken cancellationToken)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol typeSymbol || ctx.Attributes.IsEmpty)
        {
            return null;
        }

        string hintName = SchemaExtractor.BuildHintName(typeSymbol, ".DscSchema.g.cs");
        string? ns = typeSymbol.ContainingNamespace is { IsGlobalNamespace: false }
            ? typeSymbol.ContainingNamespace.ToDisplayString()
            : null;
        EquatableArray<ContainingTypeDeclaration> containing = SchemaExtractor.GetContainingTypes(typeSymbol);
        string keyword = SchemaExtractor.GetTypeKeyword(typeSymbol);

        if (!SchemaExtractor.IsTypeAndEnclosingPartial(typeSymbol, cancellationToken))
        {
            SchemaDiagnosticInfo diag = new(
                "DSCSG001",
                SchemaLocationInfo.FromLocation(typeSymbol.Locations.FirstOrDefault()),
                new EquatableArray<string>(ImmutableArray.Create(typeSymbol.Name)));
            return new DirectSchemaTarget(
                hintName,
                ns,
                containing,
                keyword,
                typeSymbol.Name,
                Schema: null,
                new EquatableArray<SchemaDiagnosticInfo>(ImmutableArray.Create(diag)));
        }

        (SchemaDocumentModel? doc, EquatableArray<SchemaDiagnosticInfo> diagnostics) =
            SchemaExtractor.ExtractDocument(typeSymbol, ctx.Attributes[0], cancellationToken);

        return new DirectSchemaTarget(hintName, ns, containing, keyword, typeSymbol.Name, doc, diagnostics);
    }

    private static ContextSchemaTarget? ExtractContextTarget(GeneratorAttributeSyntaxContext ctx, CancellationToken cancellationToken)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol contextType || ctx.Attributes.IsEmpty)
        {
            return null;
        }

        string hintName = SchemaExtractor.BuildHintName(contextType, ".DscSchemaContext.g.cs");
        string? ns = contextType.ContainingNamespace is { IsGlobalNamespace: false }
            ? contextType.ContainingNamespace.ToDisplayString()
            : null;
        EquatableArray<ContainingTypeDeclaration> containing = SchemaExtractor.GetContainingTypes(contextType);
        string keyword = SchemaExtractor.GetTypeKeyword(contextType);

        if (!SchemaExtractor.IsTypeAndEnclosingPartial(contextType, cancellationToken))
        {
            SchemaDiagnosticInfo diag = new(
                "DSCSG001",
                SchemaLocationInfo.FromLocation(contextType.Locations.FirstOrDefault()),
                new EquatableArray<string>(ImmutableArray.Create(contextType.Name)));
            return new ContextSchemaTarget(
                hintName,
                ns,
                containing,
                keyword,
                contextType.Name,
                EquatableArray<ContextSchemaEntry>.Empty,
                new EquatableArray<SchemaDiagnosticInfo>(ImmutableArray.Create(diag)));
        }

        ImmutableArray<ContextSchemaEntry>.Builder entries = ImmutableArray.CreateBuilder<ContextSchemaEntry>();
        ImmutableArray<SchemaDiagnosticInfo>.Builder allDiagnostics = ImmutableArray.CreateBuilder<SchemaDiagnosticInfo>();

        foreach (AttributeData attr in ctx.Attributes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (attr.ConstructorArguments.Length < 1 || attr.ConstructorArguments[0].Value is not INamedTypeSymbol targetType)
            {
                continue;
            }

            string? explicitPropName = SchemaExtractor.GetNamedString(attr, "PropertyName");
            string constName = !string.IsNullOrWhiteSpace(explicitPropName)
                ? explicitPropName!
                : targetType.Name + "Schema";

            (SchemaDocumentModel? doc, EquatableArray<SchemaDiagnosticInfo> diags) =
                SchemaExtractor.ExtractDocument(targetType, attr, cancellationToken);

            foreach (SchemaDiagnosticInfo d in diags)
            {
                allDiagnostics.Add(d);
            }

            if (doc is not null)
            {
                entries.Add(new ContextSchemaEntry(constName, doc));
            }
        }

        return new ContextSchemaTarget(
            hintName,
            ns,
            containing,
            keyword,
            contextType.Name,
            new EquatableArray<ContextSchemaEntry>(entries.ToImmutable()),
            new EquatableArray<SchemaDiagnosticInfo>(allDiagnostics.ToImmutable()));
    }

    private static void EmitDirectTarget(SourceProductionContext context, DirectSchemaTarget target)
    {
        bool hasErrors = false;
        foreach (SchemaDiagnosticInfo diag in target.Diagnostics)
        {
            Diagnostic d = diag.ToDiagnostic();
            if (d.Severity == DiagnosticSeverity.Error)
            {
                hasErrors = true;
            }

            context.ReportDiagnostic(d);
        }

        if (hasErrors || target.Schema is null)
        {
            return;
        }

        string schemaJson = JsonSchemaWriter.Write(target.Schema);
        string literal = SyntaxFactory.Literal(schemaJson).ToFullString();

        StringBuilder sb = new();
        AppendHeader(sb, target.Namespace, target.ContainingTypes, out int indent);
        AppendIndent(sb, indent);
        sb.Append("partial ").Append(target.TypeKeyword).Append(' ').Append(target.TypeName)
            .Append(" : global::Shmuelie.Dsc.Json.IDscJsonSchemaProvider\n");
        AppendIndent(sb, indent);
        sb.Append("{\n");
        AppendIndent(sb, indent + 1);
        sb.Append("/// <inheritdoc/>\n");
        AppendIndent(sb, indent + 1);
        sb.Append("public static string JsonSchema => ").Append(literal).Append(";\n");
        AppendIndent(sb, indent);
        sb.Append("}\n");
        AppendFooter(sb, target.Namespace, target.ContainingTypes);

        context.AddSource(target.HintName, sb.ToString());
    }

    private static void EmitContextTarget(SourceProductionContext context, ContextSchemaTarget target)
    {
        bool hasErrors = false;
        foreach (SchemaDiagnosticInfo diag in target.Diagnostics)
        {
            Diagnostic d = diag.ToDiagnostic();
            if (d.Severity == DiagnosticSeverity.Error)
            {
                hasErrors = true;
            }

            context.ReportDiagnostic(d);
        }

        if (hasErrors || target.Entries.IsEmpty)
        {
            return;
        }

        StringBuilder sb = new();
        AppendHeader(sb, target.Namespace, target.ContainingTypes, out int indent);
        AppendIndent(sb, indent);
        sb.Append("partial ").Append(target.TypeKeyword).Append(' ').Append(target.TypeName).Append('\n');
        AppendIndent(sb, indent);
        sb.Append("{\n");
        for (int i = 0; i < target.Entries.Length; i++)
        {
            ContextSchemaEntry entry = target.Entries[i];
            string schemaJson = JsonSchemaWriter.Write(entry.Schema);
            string literal = SyntaxFactory.Literal(schemaJson).ToFullString();

            AppendIndent(sb, indent + 1);
            sb.Append("public const string ").Append(entry.ConstName).Append(" = ").Append(literal).Append(";\n");
        }

        AppendIndent(sb, indent);
        sb.Append("}\n");
        AppendFooter(sb, target.Namespace, target.ContainingTypes);

        context.AddSource(target.HintName, sb.ToString());
    }

    private static void AppendHeader(
        StringBuilder sb,
        string? ns,
        EquatableArray<ContainingTypeDeclaration> containingTypes,
        out int indent)
    {
        sb.Append("// <auto-generated/>\n");
        sb.Append("#nullable enable\n\n");
        indent = 0;

        if (!string.IsNullOrEmpty(ns))
        {
            sb.Append("namespace ").Append(ns).Append('\n');
            sb.Append("{\n");
            indent++;
        }

        foreach (ContainingTypeDeclaration parent in containingTypes)
        {
            AppendIndent(sb, indent);
            sb.Append("partial ").Append(parent.Keyword).Append(' ').Append(parent.Name).Append('\n');
            AppendIndent(sb, indent);
            sb.Append("{\n");
            indent++;
        }
    }

    private static void AppendFooter(
        StringBuilder sb,
        string? ns,
        EquatableArray<ContainingTypeDeclaration> containingTypes)
    {
        int totalBlocks = containingTypes.Length + (string.IsNullOrEmpty(ns) ? 0 : 1);
        for (int i = totalBlocks - 1; i >= 0; i--)
        {
            AppendIndent(sb, i);
            sb.Append("}\n");
        }
    }

    private static void AppendIndent(StringBuilder sb, int level)
    {
        for (int i = 0; i < level; i++)
        {
            sb.Append("    ");
        }
    }
}