using System.Collections.Immutable;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Corvus.Text.Json.Validator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.SchemaGen.Tests;

public sealed class DscSchemaGeneratorTests
{
    private static readonly JsonSchema.Options OfflineSchemaOptions = new(
        allowFileSystemAndHttpResolution: false,
        alwaysAssertFormat: true);

    private static CSharpCompilation CreateCompilation(string source, string assemblyName = "SchemaGenTestAssembly")
    {
        CSharpParseOptions parseOptions = new(LanguageVersion.Latest, DocumentationMode.Parse);
        SyntaxTree tree = CSharpSyntaxTree.ParseText(source, parseOptions, path: "TestInput.cs");

        HashSet<string> referencePaths = new(StringComparer.OrdinalIgnoreCase);
        void AddAssembly(Assembly asm)
        {
            if (!string.IsNullOrEmpty(asm.Location))
            {
                referencePaths.Add(asm.Location);
            }
        }

        foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!loaded.IsDynamic)
            {
                AddAssembly(loaded);
            }
        }

        AddAssembly(typeof(object).Assembly);
        AddAssembly(typeof(Attribute).Assembly);
        AddAssembly(typeof(JsonPropertyNameAttribute).Assembly);
        AddAssembly(typeof(MinLengthAttribute).Assembly);
        AddAssembly(typeof(DescriptionAttribute).Assembly);
        AddAssembly(typeof(DscResourceSchemaAttribute).Assembly);

        List<MetadataReference> references = [.. referencePaths.Select(p => MetadataReference.CreateFromFile(p))];

        return CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation, ImmutableArray<Diagnostic> GeneratorDiagnostics) RunGenerator(string source)
    {
        CSharpCompilation compilation = CreateCompilation(source);
        CSharpGeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new DscSchemaGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)compilation.SyntaxTrees[0].Options,
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        GeneratorDriver updated = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out Compilation outputCompilation,
            out ImmutableArray<Diagnostic> generatorDiagnostics);

        return (updated.GetRunResult(), outputCompilation, generatorDiagnostics);
    }

    private static JsonSchema LoadSchemaFromText(string schemaJson)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"schemagen-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempPath, schemaJson);
            return JsonSchema.FromFile(tempPath, OfflineSchemaOptions);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static string ExtractSchemaFromCompiledType(Compilation outputCompilation, string fullTypeName, string memberName = "JsonSchema")
    {
        using MemoryStream ms = new();
        Microsoft.CodeAnalysis.Emit.EmitResult emit = outputCompilation.Emit(ms);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

        Assembly assembly = Assembly.Load(ms.ToArray());
        Type type = assembly.GetType(fullTypeName, throwOnError: true)!;
        PropertyInfo? prop = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.Static);
        if (prop is not null)
        {
            return (string)prop.GetValue(null)!;
        }

        FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.Static)!;
        return (string)field.GetValue(null)!;
    }

    [Fact]
    public void DirectPartialRecord_EmitsValidSchemaWithPrecedenceAndCompiles()
    {
        const string source = """
            using System.ComponentModel;
            using System.ComponentModel.DataAnnotations;
            using System.Text.Json.Serialization;
            using Shmuelie.Dsc.Json;

            namespace Sample.Resources;

            [DscResourceSchema(Title = "DemoTool")]
            public sealed partial record DemoProperties
            {
                /// <summary>XML summary for <c>name</c>.</summary>
                [JsonPropertyName("name")]
                [MinLength(1)]
                [RegularExpression("^[a-z0-9-]+$")]
                public required string Name { get; init; }

                [JsonPropertyName("timeout")]
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                [Range(1, 300)]
                [DefaultValue(60)]
                [Description("BCL description")]
                public int? Timeout { get; init; }

                [JsonPropertyName("mode")]
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                [DscSchemaProperty(AllowedValues = ["Fast", "Safe"], Description = "Override description")]
                [Description("Ignored lower-priority description")]
                public string? Mode { get; init; }

                /// <summary>Read-only state flag.</summary>
                [JsonPropertyName("installed")]
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                [DscSchemaProperty(ReadOnly = true)]
                public bool? Installed { get; init; }

                [JsonIgnore]
                public string? IgnoredInternal { get; init; }
            }
            """;

        (_, Compilation output, ImmutableArray<Diagnostic> diags) = RunGenerator(source);
        Assert.Empty(diags);

        string schemaJson = ExtractSchemaFromCompiledType(output, "Sample.Resources.DemoProperties");
        using JsonDocument doc = JsonDocument.Parse(schemaJson);
        JsonElement root = doc.RootElement;

        Assert.Equal("https://json-schema.org/draft/2020-12/schema", root.GetProperty("$schema"u8).GetString());
        Assert.Equal("DemoTool", root.GetProperty("title"u8).GetString());
        Assert.False(root.GetProperty("additionalProperties"u8).GetBoolean());

        JsonElement props = root.GetProperty("properties"u8);
        Assert.Equal("XML summary for name.", props.GetProperty("name"u8).GetProperty("description"u8).GetString());
        Assert.Equal(1, props.GetProperty("name"u8).GetProperty("minLength"u8).GetInt32());
        Assert.Equal("^[a-z0-9-]+$", props.GetProperty("name"u8).GetProperty("pattern"u8).GetString());
        Assert.Equal(60, props.GetProperty("timeout"u8).GetProperty("default"u8).GetInt32());
        Assert.Equal("Override description", props.GetProperty("mode"u8).GetProperty("description"u8).GetString());
        Assert.True(props.GetProperty("installed"u8).GetProperty("readOnly"u8).GetBoolean());
        Assert.False(props.TryGetProperty("IgnoredInternal"u8, out _));

        // Verify with Corvus.Text.Json.Validator
        JsonSchema schema = LoadSchemaFromText(schemaJson);
        Assert.True(schema.Validate("""{"name":"my-tool","timeout":120,"mode":"Fast","installed":true}"""));
        Assert.False(schema.Validate("""{"name":"BAD NAME"}"""));
        Assert.False(schema.Validate("""{"name":"ok","timeout":0}"""));
        Assert.False(schema.Validate("""{"name":"ok","mode":"Unknown"}"""));
        Assert.False(schema.Validate("""{"name":"ok","extra":1}"""));
    }

    [Fact]
    public void ContextClass_DscSchemaFor_EmitsConstFieldsForNonPartialModels()
    {
        const string source = """
            using System.ComponentModel.DataAnnotations;
            using System.Text.Json.Serialization;
            using Shmuelie.Dsc.Json;

            namespace Sample.Context
            {
                public sealed record ExternalModel
                {
                    [JsonPropertyName("id")]
                    [MinLength(1)]
                    public required string Id { get; init; }
                }

                [DscSchemaFor(typeof(ExternalModel), Title = "ExternalTitle", PropertyName = "CustomExternalSchema")]
                public static partial class SchemaContext;
            }
            """;

        (_, Compilation output, ImmutableArray<Diagnostic> diags) = RunGenerator(source);
        Assert.Empty(diags);

        string schemaJson = ExtractSchemaFromCompiledType(output, "Sample.Context.SchemaContext", "CustomExternalSchema");
        JsonSchema schema = LoadSchemaFromText(schemaJson);
        Assert.True(schema.Validate("""{"id":"abc"}"""));
        Assert.False(schema.Validate("""{"id":""}"""));
    }

    [Fact]
    public void NestedTypes_Collections_Dictionaries_Enums_Formats_AndRecursion_GenerateValidDefs()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Text.Json.Serialization;
            using Shmuelie.Dsc.Json;

            namespace Sample.Complex;

            [JsonConverter(typeof(JsonStringEnumConverter<RunMode>))]
            public enum RunMode
            {
                Limited,
                [JsonStringEnumMemberName("highest-available")]
                Highest
            }

            public sealed record NodeItem
            {
                [JsonPropertyName("label")]
                public required string Label { get; init; }

                [JsonPropertyName("next")]
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                public NodeItem? Next { get; init; }
            }

            public partial class OuterContainer
            {
                [DscResourceSchema]
                public sealed partial record ComplexProperties
                {
                    [JsonPropertyName("endpoint")]
                    public required Uri Endpoint { get; init; }

                    [JsonPropertyName("correlationId")]
                    public required Guid CorrelationId { get; init; }

                    [JsonPropertyName("mode")]
                    public required RunMode Mode { get; init; }

                    [JsonPropertyName("labels")]
                    public required IReadOnlyDictionary<string, string> Labels { get; init; }

                    [JsonPropertyName("node")]
                    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
                    public NodeItem? Node { get; init; }
                }
            }
            """;

        (_, Compilation output, ImmutableArray<Diagnostic> diags) = RunGenerator(source);
        Assert.Empty(diags);

        string schemaJson = ExtractSchemaFromCompiledType(output, "Sample.Complex.OuterContainer+ComplexProperties");
        JsonSchema schema = LoadSchemaFromText(schemaJson);
        Assert.True(schema.Validate("""
            {
              "endpoint": "https://example.org/api",
              "correlationId": "11111111-2222-3333-4444-555555555555",
              "mode": "highest-available",
              "labels": { "env": "prod" },
              "node": { "label": "root", "next": { "label": "child" } }
            }
            """));
        Assert.False(schema.Validate("""
            {
              "endpoint": "not a uri",
              "correlationId": "11111111-2222-3333-4444-555555555555",
              "mode": "Limited",
              "labels": {}
            }
            """));
    }

    [Fact]
    public void IncrementalGenerator_CachesUnchangedModelAcrossUnrelatedEdits()
    {
        const string source1 = """
            using System.Text.Json.Serialization;
            using Shmuelie.Dsc.Json;

            namespace Sample.Cache;

            [DscResourceSchema]
            public sealed partial record CachedProps
            {
                [JsonPropertyName("name")]
                public required string Name { get; init; }
            }
            """;

        const string source2 = source1 + "\npublic sealed class UnrelatedClass { public int X { get; set; } }\n";

        CSharpCompilation comp1 = CreateCompilation(source1, "CacheTest");
        CSharpGeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new DscSchemaGenerator().AsSourceGenerator()],
            parseOptions: (CSharpParseOptions)comp1.SyntaxTrees[0].Options,
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        GeneratorDriver run1 = driver.RunGenerators(comp1, TestContext.Current.CancellationToken);
        CSharpCompilation comp2 = comp1.ReplaceSyntaxTree(
            comp1.SyntaxTrees[0],
            CSharpSyntaxTree.ParseText(source2, (CSharpParseOptions)comp1.SyntaxTrees[0].Options, path: "TestInput.cs", cancellationToken: TestContext.Current.CancellationToken));
        GeneratorDriver run2 = run1.RunGenerators(comp2, TestContext.Current.CancellationToken);

        GeneratorRunResult secondResult = run2.GetRunResult().Results[0];
        ImmutableArray<IncrementalGeneratorRunStep> outputSteps = secondResult.TrackedOutputSteps
            .SelectMany(kvp => kvp.Value)
            .ToImmutableArray();
        Assert.NotEmpty(outputSteps);
        Assert.All(outputSteps, step =>
            Assert.All(step.Outputs, o =>
                Assert.True(
                    o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
                    $"Expected Cached or Unchanged, got {o.Reason}.")));
    }

    [Theory]
    [InlineData("DSCSG001", """
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed record NotPartial { public string Name { get; init; } = ""; }
        """)]
    [InlineData("DSCSG002", """
        using System;
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed partial record BadType { public IntPtr Handle { get; init; } }
        """)]
    [InlineData("DSCSG003", """
        using System.ComponentModel.DataAnnotations;
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed partial record BadRegex { [RegularExpression("[unclosed")] public string Val { get; init; } = ""; }
        """)]
    [InlineData("DSCSG004", """
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed partial record BadBounds { [DscSchemaProperty(MinLength = 10, MaxLength = 2)] public string Val { get; init; } = ""; }
        """)]
    [InlineData("DSCSG005", """
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed partial record BadDefault { [DscSchemaProperty(DefaultJson = "{invalid")] public string Val { get; init; } = ""; }
        """)]
    [InlineData("DSCSG006", """
        using System.Text.Json.Serialization;
        using Shmuelie.Dsc.Json;
        namespace T;
        [DscResourceSchema]
        public sealed partial record DupNames
        {
            [JsonPropertyName("dup")] public string A { get; init; } = "";
            [JsonPropertyName("dup")] public string B { get; init; } = "";
        }
        """)]
    public void InvalidModels_ReportExpectedDiagnosticWithSourceLocation(string expectedId, string source)
    {
        (GeneratorDriverRunResult result, _, ImmutableArray<Diagnostic> diags) = RunGenerator(source);
        Diagnostic diag = Assert.Single(diags, d => d.Id == expectedId);
        Assert.Equal(DiagnosticSeverity.Error, diag.Severity);
        Assert.NotEqual(Location.None, diag.Location);
        FileLinePositionSpan lineSpan = diag.Location.GetLineSpan();
        Assert.True(lineSpan.IsValid);
        Assert.True(lineSpan.StartLinePosition.Line >= 0);
        Assert.Empty(result.GeneratedTrees);
    }
}