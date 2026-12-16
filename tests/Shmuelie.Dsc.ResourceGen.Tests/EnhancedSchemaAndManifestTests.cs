using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Tests;

public sealed class EnhancedSchemaAndManifestTests
{
    [Fact]
    public void EmitsXmlSummaryDocsFromSchemaDescriptionsAcrossClassesEnumsAndRefProperties()
    {
        const string schema = """
            {
              "$schema": "https://json-schema.org/draft/2020-12/schema",
              "description": "Manages application <service> & runtime settings.",
              "type": "object",
              "required": ["mode", "level"],
              "properties": {
                "mode": {
                  "$ref": "#/$defs/RunMode"
                },
                "level": {
                  "description": "Desired verbosity level.",
                  "oneOf": [
                    { "const": "quiet", "description": "Suppresses standard output." },
                    { "const": "verbose", "description": "Emits detailed diagnostics." }
                  ]
                }
              },
              "$defs": {
                "RunMode": {
                  "description": "Execution mode for the service.",
                  "type": "string",
                  "enum": ["fast", "safe"],
                  "enumDescriptions": [
                    "Optimizes for minimal startup latency.",
                    "Validates state before applying."
                  ]
                }
              }
            }
            """;

        GenerationResult result = ResourceGenerator.Generate(
            [
                new ResourceSchemaInput
                {
                    ResourceType = "Contoso.App/Settings",
                    SchemaJson = schema
                }
            ],
            new GeneratorOptions
            {
                RootNamespace = "Contoso.Dsc",
                ContextName = "SettingsJsonContext"
            });

        Assert.Contains("Manages application &lt;service&gt; &amp; runtime settings.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Execution mode for the service.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Optimizes for minimal startup latency.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Validates state before applying.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Desired verbosity level.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Suppresses standard output.", result.CombinedCSharp, StringComparison.Ordinal);
        Assert.Contains("Emits detailed diagnostics.", result.CombinedCSharp, StringComparison.Ordinal);

        CodeEmissionAndCompileTests.AssertCompilesWithZeroDiagnostics(
            result.Files.Select(static f => f.Content).ToArray(),
            "XmlDocsAssembly");
    }

    [Fact]
    public void LoadsDscResourceManifestAndMultiResourceManifestListViaCliAndApi()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-resmanifest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string singleManifestPath = Path.Combine(tempDir, "widget.dsc.resource.json");
            File.WriteAllText(singleManifestPath, """
                {
                  "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
                  "type": "Contoso.Tools/Widget",
                  "version": "1.0.0",
                  "description": "Manages Contoso widgets.",
                  "schema": {
                    "embedded": {
                      "type": "object",
                      "required": ["name"],
                      "properties": {
                        "name": { "type": "string", "description": "Widget identifier." },
                        "enabled": { "type": "boolean" }
                      }
                    }
                  }
                }
                """);

            IReadOnlyList<ResourceSchemaInput> inputs = ResourceGenerator.LoadDscResourceManifest(singleManifestPath);
            ResourceSchemaInput single = Assert.Single(inputs);
            Assert.Equal("Contoso.Tools/Widget", single.ResourceType);
            Assert.Equal("Manages Contoso widgets.", single.DescriptionOverride);

            using StringWriter stdout = new();
            using StringWriter stderr = new();
            int exitCode = Program.Execute(
                ["generate", "--resource-manifest", singleManifestPath, "--namespace", "Contoso.Dsc", "--context-name", "WidgetJsonContext"],
                TextReader.Null,
                stdout,
                stderr);

            Assert.Equal(0, exitCode);
            string code = stdout.ToString();
            Assert.Contains("public const string ResourceType = \"Contoso.Tools/Widget\";", code, StringComparison.Ordinal);
            Assert.Contains("Manages Contoso widgets.", code, StringComparison.Ordinal);
            Assert.Contains("Widget identifier.", code, StringComparison.Ordinal);

            CodeEmissionAndCompileTests.AssertCompilesWithZeroDiagnostics([code], "SingleManifestCliAssembly");

            // Multi-resource manifest list (*.dsc.manifests.json)
            string multiPath = Path.Combine(tempDir, "suite.dsc.manifests.json");
            File.WriteAllText(multiPath, """
                {
                  "resources": [
                    {
                      "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
                      "type": "Contoso.Suite/Alpha",
                      "version": "1.0.0",
                      "schema": {
                        "embedded": {
                          "type": "object",
                          "properties": { "a": { "type": "string" } }
                        }
                      }
                    },
                    {
                      "$schema": "https://aka.ms/dsc/schemas/v3/bundled/resource/manifest.json",
                      "type": "Contoso.Suite/Beta",
                      "version": "1.0.0",
                      "schema": {
                        "embedded": {
                          "type": "object",
                          "properties": { "b": { "type": "integer" } }
                        }
                      }
                    }
                  ]
                }
                """);

            IReadOnlyList<ResourceSchemaInput> multiInputs = ResourceGenerator.LoadDscResourceManifest(multiPath);
            Assert.Equal(2, multiInputs.Count);
            GenerationResult multiGen = ResourceGenerator.Generate(multiInputs, new GeneratorOptions
            {
                RootNamespace = "Contoso.Dsc",
                ContextName = "SuiteJsonContext"
            });
            CodeEmissionAndCompileTests.AssertCompilesWithZeroDiagnostics(
                multiGen.Files.Select(static f => f.Content).ToArray(),
                "MultiManifestAssembly");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void ResolvesRelativeExternalFileRefsAndBroaderAllOfOneOfAnyOfConstructs()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dsc-extref-{Guid.NewGuid():N}");
        string sharedDir = Path.Combine(tempDir, "shared");
        Directory.CreateDirectory(sharedDir);
        try
        {
            File.WriteAllText(Path.Combine(sharedDir, "common.schema.json"), """
                {
                  "$schema": "https://json-schema.org/draft/2020-12/schema",
                  "$defs": {
                    "Endpoint": {
                      "description": "Network endpoint configuration.",
                      "type": "object",
                      "required": ["host"],
                      "properties": {
                        "host": { "type": "string", "description": "Endpoint hostname." },
                        "port": { "$ref": "#/$defs/Port" }
                      }
                    },
                    "Port": {
                      "description": "TCP port number.",
                      "type": "integer",
                      "minimum": 1,
                      "maximum": 65535
                    },
                    "KnownTier": {
                      "type": "string",
                      "enum": ["basic", "standard"]
                    }
                  }
                }
                """);

            string mainSchemaPath = Path.Combine(tempDir, "service.schema.json");
            File.WriteAllText(mainSchemaPath, """
                {
                  "$schema": "https://json-schema.org/draft/2020-12/schema",
                  "type": "object",
                  "required": ["endpoint", "wrappedPort", "tier", "mergedEnum"],
                  "properties": {
                    "endpoint": {
                      "$ref": "./shared/common.schema.json#/$defs/Endpoint"
                    },
                    "wrappedPort": {
                      "description": "Primary listener port.",
                      "allOf": [
                        { "$ref": "./shared/common.schema.json#/$defs/Port" }
                      ]
                    },
                    "tier": {
                      "description": "Known or custom tier name.",
                      "anyOf": [
                        { "$ref": "./shared/common.schema.json#/$defs/KnownTier" },
                        { "type": "string" }
                      ]
                    },
                    "mergedEnum": {
                      "oneOf": [
                        { "enum": ["alpha", "beta"], "enumDescriptions": ["Alpha channel.", "Beta channel."] },
                        { "const": "stable", "description": "Stable release channel." }
                      ]
                    },
                    "singleBranch": {
                      "oneOf": [
                        { "type": "string" }
                      ]
                    }
                  }
                }
                """);

            GenerationResult result = ResourceGenerator.Generate(
                [
                    new ResourceSchemaInput
                    {
                        ResourceType = "Contoso.Net/Service",
                        SchemaJson = File.ReadAllText(mainSchemaPath),
                        BaseDirectory = tempDir
                    }
                ],
                new GeneratorOptions
                {
                    RootNamespace = "Contoso.Dsc",
                    ContextName = "NetServiceJsonContext"
                });

            Assert.Empty(result.Warnings);
            Assert.Contains("public sealed record Endpoint", result.CombinedCSharp, StringComparison.Ordinal);
            Assert.Contains("public required int WrappedPort { get; init; }", result.CombinedCSharp, StringComparison.Ordinal);
            Assert.Contains("public required string Tier { get; init; }", result.CombinedCSharp, StringComparison.Ordinal);
            Assert.Contains("public string? SingleBranch { get; init; }", result.CombinedCSharp, StringComparison.Ordinal);
            Assert.Contains("Alpha channel.", result.CombinedCSharp, StringComparison.Ordinal);
            Assert.Contains("Stable release channel.", result.CombinedCSharp, StringComparison.Ordinal);

            CodeEmissionAndCompileTests.AssertCompilesWithZeroDiagnostics(
                result.Files.Select(static f => f.Content).ToArray(),
                "ExternalRefAndCombinatorsAssembly");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}