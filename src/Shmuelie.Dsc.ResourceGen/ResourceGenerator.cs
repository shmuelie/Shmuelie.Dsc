using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.ResourceGen.Emission;
using Shmuelie.Dsc.ResourceGen.Models;
using Shmuelie.Dsc.ResourceGen.Schema;

namespace Shmuelie.Dsc.ResourceGen;

/// <summary>
/// Result of running <see cref="ResourceGenerator"/> over one or more resource schemas.
/// </summary>
internal sealed record GenerationResult(
    IReadOnlyList<GeneratedFile> Files,
    string CombinedCSharp,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Orchestrates mapping DSC v3 JSON schemas into C# resource types and writing files or stdout output.
/// </summary>
internal static class ResourceGenerator
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Generates C# source files and a combined compilation unit from <paramref name="inputs"/>.
    /// </summary>
    internal static GenerationResult Generate(
        IReadOnlyList<ResourceSchemaInput> inputs,
        GeneratorOptions options)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(options);

        if (inputs.Count == 0)
        {
            throw new ArgumentException("At least one resource schema input is required.", nameof(inputs));
        }

        SchemaMapper mapper = new(options);
        List<ResourcePlan> plans = new(inputs.Count);
        List<string> warnings = [];

        foreach (ResourceSchemaInput input in inputs)
        {
            ResourcePlan plan = mapper.Map(input);
            plans.Add(plan);
            warnings.AddRange(plan.Warnings);
        }

        IReadOnlyList<GeneratedFile> files = CSharpCodeEmitter.EmitFiles(plans, options);
        string combined = CSharpCodeEmitter.EmitSingleCompilationUnit(plans, options);
        return new GenerationResult(files, combined, warnings);
    }

    /// <summary>
    /// Loads a <see cref="GeneratorManifest"/> and resolves all schema inputs relative to the manifest directory.
    /// </summary>
    internal static (GeneratorManifest Manifest, IReadOnlyList<ResourceSchemaInput> Inputs) LoadManifest(
        string manifestPath,
        Func<string, (bool Success, string? SchemaJson, string? Error)>? fallbackSchemaFetcher = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);

        string fullManifestPath = Path.GetFullPath(manifestPath);
        string manifestDirectory = Path.GetDirectoryName(fullManifestPath)!;
        string json = File.ReadAllText(fullManifestPath);
        GeneratorManifest manifest = JsonSerializer.Deserialize(json, ResourceGenJsonContext.Default.GeneratorManifest)
            ?? throw new InvalidDataException($"Manifest '{fullManifestPath}' could not be deserialized.");

        List<ResourceSchemaInput> inputs = new(manifest.Resources.Count);
        foreach (ManifestResourceEntry entry in manifest.Resources)
        {
            string schemaJson;
            if (!string.IsNullOrWhiteSpace(entry.SchemaPath))
            {
                string resolvedSchemaPath = Path.IsPathRooted(entry.SchemaPath)
                    ? entry.SchemaPath
                    : Path.GetFullPath(Path.Combine(manifestDirectory, entry.SchemaPath));
                schemaJson = File.ReadAllText(resolvedSchemaPath);
            }
            else if (fallbackSchemaFetcher is not null)
            {
                (bool success, string? fetched, string? error) = fallbackSchemaFetcher(entry.ResourceType);
                if (!success || string.IsNullOrWhiteSpace(fetched))
                {
                    throw new InvalidOperationException(
                        $"Manifest entry '{entry.ResourceType}' has no schemaPath and dsc lookup failed: {error}");
                }

                schemaJson = fetched;
            }
            else
            {
                throw new ArgumentException($"Manifest entry '{entry.ResourceType}' is missing 'schemaPath'.");
            }

            inputs.Add(new ResourceSchemaInput
            {
                ResourceType = entry.ResourceType,
                SchemaJson = schemaJson,
                NamespaceOverride = entry.Namespace,
                ClassNameOverride = entry.ClassName,
                MetadataTypeOverride = entry.MetadataType
            });
        }

        return (manifest, inputs);
    }

    /// <summary>
    /// Writes generated files to <paramref name="outputDirectory"/>, honoring <paramref name="overwrite"/> and <paramref name="clean"/>.
    /// </summary>
    internal static void WriteFilesToDirectory(
        string outputDirectory,
        IReadOnlyList<GeneratedFile> files,
        bool overwrite,
        bool clean,
        bool dryRun,
        TextWriter log)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(log);

        string fullOutputRoot = Path.GetFullPath(outputDirectory);

        if (clean && Directory.Exists(fullOutputRoot))
        {
            foreach (string existing in Directory.EnumerateFiles(fullOutputRoot, "*.cs", SearchOption.AllDirectories))
            {
                if (dryRun)
                {
                    log.WriteLine($"[dry-run] Would delete {existing}");
                }
                else
                {
                    File.Delete(existing);
                }
            }
        }

        foreach (GeneratedFile file in files)
        {
            string targetPath = Path.GetFullPath(Path.Combine(fullOutputRoot, file.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!targetPath.StartsWith(fullOutputRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Refusing to write outside output directory: '{file.RelativePath}'.");
            }

            if (File.Exists(targetPath) && !overwrite && !clean)
            {
                throw new IOException($"Target file already exists (pass --overwrite or --clean): '{targetPath}'.");
            }

            if (dryRun)
            {
                log.WriteLine($"[dry-run] Would write {targetPath} ({file.Content.Length} chars)");
                continue;
            }

            string? dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(targetPath, file.Content, Utf8NoBom);
        }
    }
}