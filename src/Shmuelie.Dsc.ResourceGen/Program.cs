using System.CommandLine;
using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.ResourceGen;
using Shmuelie.Dsc.ResourceGen.Discovery;
using Shmuelie.Dsc.ResourceGen.Models;

return Execute(args, Console.In, Console.Out, Console.Error);

internal static partial class Program
{
    internal static int Execute(
        string[] args,
        TextReader stdin,
        TextWriter stdout,
        TextWriter stderr)
    {
        RootCommand root = BuildRootCommand(stdin, stdout, stderr);
        ParseResult parseResult = root.Parse(args);
        return parseResult.Invoke();
    }

    internal static RootCommand BuildRootCommand(
        TextReader stdin,
        TextWriter stdout,
        TextWriter stderr)
    {
        Option<string?> resourceTypeOption = new("--resource-type", "-r")
        {
            Description = "Canonical DSC resource type (for example Microsoft.Windows/Registry)."
        };
        Option<string?> schemaOption = new("--schema", "-s")
        {
            Description = "Path to a JSON Schema file, or '-' to read schema JSON from standard input."
        };
        Option<string?> manifestOption = new("--manifest", "-m")
        {
            Description = "Path to a batch generation manifest JSON file."
        };
        Option<string?> resourceManifestOption = new("--resource-manifest")
        {
            Description = "Path to a DSC v3 resource manifest (*.dsc.resource.json or *.dsc.manifests.json) file."
        };
        Option<bool> fromDscOption = new("--from-dsc")
        {
            Description = "Discover resources and schemas using the local `dsc` CLI."
        };
        Option<string?> resourceFilterOption = new("--resource")
        {
            Description = "Optional resource name filter passed to `dsc resource list` when using --from-dsc."
        };
        Option<string?> outputOption = new("--output", "-o")
        {
            Description = "Target output directory, or '-' to write generated code to standard output. Defaults to stdout when omitted."
        };
        Option<bool> stdoutOption = new("--stdout")
        {
            Description = "Write generated output to standard output instead of files."
        };
        Option<StdoutOutputFormat> stdoutFormatOption = new("--output-format")
        {
            Description = "Stdout output format: 'csharp' (single compilation unit) or 'json' (file map).",
            DefaultValueFactory = _ => StdoutOutputFormat.CSharp
        };
        Option<string?> namespaceOption = new("--namespace", "-n")
        {
            Description = "Root C# namespace for generated types (default: Shmuelie.Dsc.GeneratedResources)."
        };
        Option<string?> contextNameOption = new("--context-name")
        {
            Description = "Optional JsonSerializerContext class name to emit. Omit to skip generating a public context."
        };
        Option<string?> metadataTypeOption = new("--metadata-type")
        {
            Description = "Metadata POCO type name used on generated resource classes (default: DscMetadata)."
        };
        Option<OutputLayout?> layoutOption = new("--layout")
        {
            Description = "Directory/JSON file layout: 'per-type' (default) or 'per-resource'."
        };
        Option<bool?> friendAssemblyOption = new("--friend-assembly")
        {
            Description = "Emit `protected internal override` for assemblies listed in Shmuelie.Dsc.Json InternalsVisibleTo."
        };
        Option<bool> overwriteOption = new("--overwrite")
        {
            Description = "Overwrite existing `.cs` files when writing to a directory."
        };
        Option<bool> cleanOption = new("--clean")
        {
            Description = "Delete existing `.cs` files in the output directory before writing."
        };
        Option<bool> dryRunOption = new("--dry-run")
        {
            Description = "Preview planned disk writes without modifying files."
        };

        Command generateCommand = new(
            "generate",
            "Generate strongly-typed C# DSC v3 resource records from JSON Schemas.")
        {
            Options =
            {
                resourceTypeOption,
                schemaOption,
                manifestOption,
                resourceManifestOption,
                fromDscOption,
                resourceFilterOption,
                outputOption,
                stdoutOption,
                stdoutFormatOption,
                namespaceOption,
                contextNameOption,
                metadataTypeOption,
                layoutOption,
                friendAssemblyOption,
                overwriteOption,
                cleanOption,
                dryRunOption
            }
        };

        generateCommand.SetAction(parseResult =>
        {
            try
            {
                string? resourceType = parseResult.GetValue(resourceTypeOption);
                string? schemaPath = parseResult.GetValue(schemaOption);
                string? manifestPath = parseResult.GetValue(manifestOption);
                string? resourceManifestPath = parseResult.GetValue(resourceManifestOption);
                bool fromDsc = parseResult.GetValue(fromDscOption);
                string? resourceFilter = parseResult.GetValue(resourceFilterOption);
                string? output = parseResult.GetValue(outputOption);
                bool forceStdout = parseResult.GetValue(stdoutOption);
                StdoutOutputFormat stdoutFormat = parseResult.GetValue(stdoutFormatOption);
                string? rootNs = parseResult.GetValue(namespaceOption);
                string? contextName = parseResult.GetValue(contextNameOption);
                string? metadataType = parseResult.GetValue(metadataTypeOption);
                OutputLayout? layout = parseResult.GetValue(layoutOption);
                bool? friendAssembly = parseResult.GetValue(friendAssemblyOption);
                bool overwrite = parseResult.GetValue(overwriteOption);
                bool clean = parseResult.GetValue(cleanOption);
                bool dryRun = parseResult.GetValue(dryRunOption);

                List<string> discoveryWarnings = [];
                GeneratorManifest? manifest = null;
                IReadOnlyList<ResourceSchemaInput> inputs;

                int modeCount = (manifestPath is not null ? 1 : 0)
                    + (resourceManifestPath is not null ? 1 : 0)
                    + (fromDsc ? 1 : 0)
                    + (resourceType is not null || schemaPath is not null ? 1 : 0);

                if (modeCount != 1)
                {
                    stderr.WriteLine("Specify exactly one input source: (--resource-type and --schema), --manifest, --resource-manifest, or --from-dsc.");
                    return 2;
                }

                if (resourceManifestPath is not null)
                {
                    DscCliRunner? dscRunner = null;
                    inputs = ResourceGenerator.LoadDscResourceManifest(
                        resourceManifestPath,
                        type =>
                        {
                            dscRunner ??= new DscCliRunner();
                            return dscRunner.TryFetchSchema(type, out string? fetched, out string? err)
                                ? (true, fetched, null)
                                : (false, null, err);
                        });
                }
                else if (manifestPath is not null)
                {
                    DscCliRunner? dscRunner = null;
                    (manifest, inputs) = ResourceGenerator.LoadManifest(
                        manifestPath,
                        type =>
                        {
                            dscRunner ??= new DscCliRunner();
                            return dscRunner.TryFetchSchema(type, out string? fetched, out string? err)
                                ? (true, fetched, null)
                                : (false, null, err);
                        });
                }
                else if (fromDsc)
                {
                    DscCliRunner dscRunner = new();
                    inputs = dscRunner.FetchSchemas(resourceFilter, discoveryWarnings);
                    if (inputs.Count == 0)
                    {
                        foreach (string warning in discoveryWarnings)
                        {
                            stderr.WriteLine($"Warning: {warning}");
                        }

                        stderr.WriteLine("No DSC resource schemas were retrieved.");
                        return 1;
                    }
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(resourceType))
                    {
                        stderr.WriteLine("--resource-type is required when specifying --schema.");
                        return 2;
                    }

                    string schemaJson;
                    string? schemaBaseDir = null;
                    if (string.Equals(schemaPath, "-", StringComparison.Ordinal) || schemaPath is null)
                    {
                        if (schemaPath is null && !Console.IsInputRedirected && ReferenceEquals(stdin, Console.In))
                        {
                            stderr.WriteLine("--schema is required unless reading schema JSON from standard input.");
                            return 2;
                        }

                        schemaJson = stdin.ReadToEnd();
                    }
                    else
                    {
                        string fullSchemaPath = Path.GetFullPath(schemaPath);
                        schemaJson = File.ReadAllText(fullSchemaPath);
                        schemaBaseDir = Path.GetDirectoryName(fullSchemaPath);
                    }

                    inputs =
                    [
                        new ResourceSchemaInput
                        {
                            ResourceType = resourceType,
                            SchemaJson = schemaJson,
                            BaseDirectory = schemaBaseDir
                        }
                    ];
                }

                GeneratorOptions options = new()
                {
                    RootNamespace = rootNs ?? manifest?.RootNamespace ?? "Shmuelie.Dsc.GeneratedResources",
                    ContextName = contextName ?? manifest?.ContextName,
                    MetadataType = metadataType ?? manifest?.MetadataType ?? "DscMetadata",
                    Layout = layout ?? manifest?.Layout ?? OutputLayout.PerType,
                    FriendAssembly = friendAssembly ?? manifest?.FriendAssembly ?? false
                };

                GenerationResult result = ResourceGenerator.Generate(inputs, options);

                foreach (string warning in discoveryWarnings.Concat(result.Warnings))
                {
                    stderr.WriteLine($"Warning: {warning}");
                }

                bool writeToStdout = forceStdout || string.IsNullOrWhiteSpace(output) || string.Equals(output, "-", StringComparison.Ordinal);
                if (writeToStdout)
                {
                    if (stdoutFormat == StdoutOutputFormat.Json)
                    {
                        StdoutJsonBundle bundle = new(result.Files);
                        stdout.WriteLine(JsonSerializer.Serialize(bundle, ResourceGenJsonContext.Default.StdoutJsonBundle));
                    }
                    else
                    {
                        stdout.Write(result.CombinedCSharp);
                    }

                    return 0;
                }

                ResourceGenerator.WriteFilesToDirectory(
                    output!,
                    result.Files,
                    overwrite,
                    clean,
                    dryRun,
                    stderr);

                if (!dryRun)
                {
                    stderr.WriteLine($"Generated {result.Files.Count} file(s) for {inputs.Count} resource(s) in '{Path.GetFullPath(output!)}'.");
                }

                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException
                or IOException
                or UnauthorizedAccessException
                or InvalidDataException
                or InvalidOperationException
                or TimeoutException
                or JsonException)
            {
                stderr.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        });

        Option<string> snapshotOutputOption = new("--output", "-o")
        {
            Description = "Directory where raw `.schema.json` files and `manifest.json` should be written.",
            Required = true
        };
        Option<string?> snapshotFilterOption = new("--resource")
        {
            Description = "Optional resource name filter passed to `dsc resource list`."
        };
        Option<string?> snapshotNamespaceOption = new("--namespace", "-n")
        {
            Description = "Default rootNamespace recorded in the generated manifest.json."
        };

        Command snapshotCommand = new(
            "snapshot",
            "Fetch schemas from local `dsc` and save raw JSON schemas plus a batch manifest.json.")
        {
            Options = { snapshotOutputOption, snapshotFilterOption, snapshotNamespaceOption }
        };

        snapshotCommand.SetAction(parseResult =>
        {
            try
            {
                string outputDir = Path.GetFullPath(parseResult.GetValue(snapshotOutputOption)!);
                string? filter = parseResult.GetValue(snapshotFilterOption);
                string? rootNs = parseResult.GetValue(snapshotNamespaceOption);

                DscCliRunner runner = new();
                List<string> warnings = [];
                IReadOnlyList<ResourceSchemaInput> inputs = runner.FetchSchemas(filter, warnings);
                foreach (string warning in warnings)
                {
                    stderr.WriteLine($"Warning: {warning}");
                }

                Directory.CreateDirectory(outputDir);
                UTF8Encoding utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
                List<ManifestResourceEntry> entries = new(inputs.Count);

                foreach (ResourceSchemaInput input in inputs)
                {
                    string safeName = input.ResourceType.Replace('/', '.').Replace('\\', '.');
                    string fileName = $"{safeName}.schema.json";
                    File.WriteAllText(Path.Combine(outputDir, fileName), input.SchemaJson, utf8NoBom);
                    entries.Add(new ManifestResourceEntry
                    {
                        ResourceType = input.ResourceType,
                        SchemaPath = fileName
                    });
                }

                GeneratorManifest manifest = new()
                {
                    RootNamespace = rootNs ?? "Shmuelie.Dsc.GeneratedResources",
                    Resources = entries
                };

                string manifestPath = Path.Combine(outputDir, "manifest.json");
                File.WriteAllText(
                    manifestPath,
                    JsonSerializer.Serialize(manifest, ResourceGenJsonContext.Default.GeneratorManifest),
                    utf8NoBom);

                stderr.WriteLine($"Saved {entries.Count} schema(s) and '{manifestPath}'.");
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException
                or IOException
                or UnauthorizedAccessException
                or InvalidOperationException
                or TimeoutException
                or JsonException)
            {
                stderr.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        });

        return new RootCommand("Generate strongly-typed C# DSC v3 resource models from JSON schemas.")
        {
            Subcommands = { generateCommand, snapshotCommand }
        };
    }
}