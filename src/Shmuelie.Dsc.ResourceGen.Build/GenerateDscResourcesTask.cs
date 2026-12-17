using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Build;

/// <summary>
/// MSBuild task that invokes the shared <c>ResourceGen</c> engine before <c>CoreCompile</c> with
/// incremental SHA-256 fingerprinting and stale-file pruning.
/// </summary>
public sealed class GenerateDscResourcesTask : Microsoft.Build.Utilities.Task
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Gets or sets the <c>DscResourceSchema</c> items to generate from.</summary>
    public ITaskItem[] Schemas { get; set; } = [];

    /// <summary>Gets or sets the <c>DscResourceManifest</c> items to generate from.</summary>
    public ITaskItem[] Manifests { get; set; } = [];

    /// <summary>Gets or sets the output directory for emitted <c>.g.cs</c> files.</summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>Gets or sets the stamp file path used for incremental build tracking.</summary>
    [Required]
    public string StampFile { get; set; } = string.Empty;

    /// <summary>Gets or sets the root C# namespace for generated types.</summary>
    public string RootNamespace { get; set; } = "Shmuelie.Dsc.GeneratedResources";

    /// <summary>Gets or sets the optional <c>JsonSerializerContext</c> class name to emit.</summary>
    public string? ContextName { get; set; }

    /// <summary>Gets or sets the metadata type name used on generated resource classes.</summary>
    public string MetadataType { get; set; } = "DscMetadata";

    /// <summary>Gets or sets the output file layout (<c>per-type</c> or <c>per-resource</c>).</summary>
    public string Layout { get; set; } = "per-type";

    /// <summary>Gets or sets whether to emit <c>protected internal override</c> for friend assemblies.</summary>
    public bool FriendAssembly { get; set; }

    /// <summary>Gets the list of generated <c>.g.cs</c> files added to <c>@(Compile)</c>.</summary>
    [Output]
    public ITaskItem[] GeneratedFiles { get; private set; } = [];

    /// <summary>Gets a value indicating whether code generation actually executed (false when up to date).</summary>
    [Output]
    public bool DidGenerate { get; private set; }

    /// <inheritdoc/>
    public override bool Execute()
    {
        try
        {
            string fullOutputDir = Path.GetFullPath(OutputDirectory);
            string fullStampPath = Path.GetFullPath(StampFile);

            if ((Schemas is null || Schemas.Length == 0) && (Manifests is null || Manifests.Length == 0))
            {
                PruneStaleFiles(fullOutputDir, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                if (File.Exists(fullStampPath))
                {
                    File.Delete(fullStampPath);
                }

                GeneratedFiles = [];
                DidGenerate = false;
                return true;
            }

            OutputLayout parsedLayout = ParseLayout(Layout);
            List<ResourceSchemaInput> inputs = [];
            List<string> trackedFiles = [];
            string? manifestRootNs = null;
            string? manifestContextName = null;
            string? manifestMetadataType = null;
            OutputLayout? manifestLayout = null;
            bool? manifestFriendAssembly = null;

            if (Schemas is not null)
            {
                foreach (ITaskItem item in Schemas)
                {
                    string fullSchemaPath = Path.GetFullPath(item.ItemSpec);
                    if (!File.Exists(fullSchemaPath))
                    {
                        Log.LogError($"DscResourceSchema file not found: '{fullSchemaPath}'.");
                        return false;
                    }

                    string resourceType = item.GetMetadata("ResourceType");
                    if (string.IsNullOrWhiteSpace(resourceType))
                    {
                        Log.LogError($"DscResourceSchema '{item.ItemSpec}' is missing required 'ResourceType' metadata.");
                        return false;
                    }

                    string schemaJson = File.ReadAllText(fullSchemaPath);
                    string? baseDir = Path.GetDirectoryName(fullSchemaPath);
                    trackedFiles.Add(fullSchemaPath);
                    CollectRelativeReferencedFiles(schemaJson, baseDir, trackedFiles);

                    inputs.Add(new ResourceSchemaInput
                    {
                        ResourceType = resourceType.Trim(),
                        SchemaJson = schemaJson,
                        NamespaceOverride = NullIfWhiteSpace(item.GetMetadata("Namespace")),
                        ClassNameOverride = NullIfWhiteSpace(item.GetMetadata("ClassName")),
                        MetadataTypeOverride = NullIfWhiteSpace(item.GetMetadata("MetadataType")),
                        BaseDirectory = baseDir
                    });
                }
            }

            if (Manifests is not null)
            {
                foreach (ITaskItem item in Manifests)
                {
                    string fullManifestPath = Path.GetFullPath(item.ItemSpec);
                    if (!File.Exists(fullManifestPath))
                    {
                        Log.LogError($"DscResourceManifest file not found: '{fullManifestPath}'.");
                        return false;
                    }

                    trackedFiles.Add(fullManifestPath);
                    string rawManifest = File.ReadAllText(fullManifestPath);
                    using JsonDocument peek = JsonDocument.Parse(rawManifest);
                    bool isDscResourceManifest = peek.RootElement.ValueKind == JsonValueKind.Object
                        && (peek.RootElement.TryGetProperty("type", out _)
                            || (peek.RootElement.TryGetProperty("resources", out JsonElement resArr)
                                && resArr.ValueKind == JsonValueKind.Array
                                && resArr.GetArrayLength() > 0
                                && resArr[0].ValueKind == JsonValueKind.Object
                                && resArr[0].TryGetProperty("type", out _)));

                    if (isDscResourceManifest)
                    {
                        IReadOnlyList<ResourceSchemaInput> extracted = ResourceGenerator.LoadDscResourceManifest(fullManifestPath);
                        foreach (ResourceSchemaInput extractedInput in extracted)
                        {
                            CollectRelativeReferencedFiles(extractedInput.SchemaJson, extractedInput.BaseDirectory, trackedFiles);
                            inputs.Add(extractedInput);
                        }
                    }
                    else
                    {
                        (GeneratorManifest batchManifest, IReadOnlyList<ResourceSchemaInput> batchInputs) = ResourceGenerator.LoadManifest(fullManifestPath);
                        manifestRootNs ??= batchManifest.RootNamespace;
                        manifestContextName ??= batchManifest.ContextName;
                        manifestMetadataType ??= batchManifest.MetadataType;
                        manifestLayout ??= batchManifest.Layout;
                        manifestFriendAssembly ??= batchManifest.FriendAssembly;

                        string manifestDir = Path.GetDirectoryName(fullManifestPath)!;
                        foreach (ManifestResourceEntry entry in batchManifest.Resources)
                        {
                            if (!string.IsNullOrWhiteSpace(entry.SchemaPath))
                            {
                                string resolved = Path.IsPathRooted(entry.SchemaPath)
                                    ? entry.SchemaPath
                                    : Path.GetFullPath(Path.Combine(manifestDir, entry.SchemaPath));
                                trackedFiles.Add(resolved);
                            }
                        }

                        foreach (ResourceSchemaInput batchInput in batchInputs)
                        {
                            CollectRelativeReferencedFiles(batchInput.SchemaJson, batchInput.BaseDirectory, trackedFiles);
                            inputs.Add(batchInput);
                        }
                    }
                }
            }

            GeneratorOptions options = new()
            {
                RootNamespace = NullIfWhiteSpace(RootNamespace) ?? manifestRootNs ?? "Shmuelie.Dsc.GeneratedResources",
                ContextName = NullIfWhiteSpace(ContextName) ?? manifestContextName,
                MetadataType = NullIfWhiteSpace(MetadataType) ?? manifestMetadataType ?? "DscMetadata",
                Layout = manifestLayout ?? parsedLayout,
                FriendAssembly = FriendAssembly || (manifestFriendAssembly ?? false)
            };

            string fingerprint = ComputeFingerprint(options, inputs, trackedFiles);

            if (TryReadUpToDateStamp(fullStampPath, fingerprint, out IReadOnlyList<string> existingFiles))
            {
                Log.LogMessage(MessageImportance.Low, $"DscResourceGen outputs are up to date ({existingFiles.Count} file(s)).");
                GeneratedFiles = existingFiles.Select(static f => (ITaskItem)new TaskItem(f)).ToArray();
                DidGenerate = false;
                return true;
            }

            GenerationResult result = ResourceGenerator.Generate(inputs, options);
            foreach (string warning in result.Warnings)
            {
                Log.LogWarning($"DscResourceGen: {warning}");
            }

            Directory.CreateDirectory(fullOutputDir);
            HashSet<string> emittedPaths = new(StringComparer.OrdinalIgnoreCase);
            List<string> orderedPaths = new(result.Files.Count);

            foreach (GeneratedFile file in result.Files)
            {
                string gcsRelative = file.RelativePath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                    ? file.RelativePath
                    : file.RelativePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                        ? $"{file.RelativePath[..^3]}.g.cs"
                        : $"{file.RelativePath}.g.cs";

                string targetPath = Path.GetFullPath(Path.Combine(fullOutputDir, gcsRelative.Replace('/', Path.DirectorySeparatorChar)));
                if (!targetPath.StartsWith(fullOutputDir, StringComparison.OrdinalIgnoreCase))
                {
                    Log.LogError($"Refusing to write generated file outside OutputDirectory: '{gcsRelative}'.");
                    return false;
                }

                string? parentDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                // Write only if content changed so Roslyn incremental compilation keeps untouched timestamps
                if (!File.Exists(targetPath) || !string.Equals(File.ReadAllText(targetPath), file.Content, StringComparison.Ordinal))
                {
                    File.WriteAllText(targetPath, file.Content, Utf8NoBom);
                }

                emittedPaths.Add(targetPath);
                orderedPaths.Add(targetPath);
            }

            PruneStaleFiles(fullOutputDir, emittedPaths);

            string? stampDir = Path.GetDirectoryName(fullStampPath);
            if (!string.IsNullOrEmpty(stampDir))
            {
                Directory.CreateDirectory(stampDir);
            }

            string stampJson = JsonSerializer.Serialize(
                new DscResourceGenStamp(fingerprint, orderedPaths),
                DscResourceGenBuildJsonContext.Default.DscResourceGenStamp);
            File.WriteAllText(fullStampPath, stampJson, Utf8NoBom);

            GeneratedFiles = orderedPaths.Select(static f => (ITaskItem)new TaskItem(f)).ToArray();
            DidGenerate = true;
            Log.LogMessage(MessageImportance.Normal, $"DscResourceGen generated {orderedPaths.Count} file(s) in '{fullOutputDir}'.");
            return true;
        }
        catch (Exception ex)
        {
            Log.LogErrorFromException(ex, showStackTrace: false);
            return false;
        }
    }

    private static OutputLayout ParseLayout(string? layout)
    {
        return string.Equals(layout?.Trim(), "per-resource", StringComparison.OrdinalIgnoreCase)
            ? OutputLayout.PerResource
            : OutputLayout.PerType;
    }

    private static string? NullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool TryReadUpToDateStamp(string stampPath, string expectedFingerprint, out IReadOnlyList<string> files)
    {
        files = [];
        if (!File.Exists(stampPath))
        {
            return false;
        }

        try
        {
            DscResourceGenStamp? stamp = JsonSerializer.Deserialize(
                File.ReadAllText(stampPath),
                DscResourceGenBuildJsonContext.Default.DscResourceGenStamp);
            if (stamp is null || !string.Equals(stamp.Fingerprint, expectedFingerprint, StringComparison.Ordinal))
            {
                return false;
            }

            foreach (string file in stamp.Files)
            {
                if (!File.Exists(file))
                {
                    return false;
                }
            }

            files = stamp.Files;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void PruneStaleFiles(string outputDirectory, HashSet<string> expectedFiles)
    {
        if (!Directory.Exists(outputDirectory))
        {
            return;
        }

        foreach (string existing in Directory.EnumerateFiles(outputDirectory, "*.g.cs", SearchOption.AllDirectories))
        {
            string fullExisting = Path.GetFullPath(existing);
            if (!expectedFiles.Contains(fullExisting))
            {
                File.Delete(fullExisting);
            }
        }
    }

    private static void CollectRelativeReferencedFiles(string schemaJson, string? baseDirectory, List<string> trackedFiles)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(schemaJson);
            CollectRefsRecursive(doc.RootElement, baseDirectory, trackedFiles, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
        }
    }

    private static void CollectRefsRecursive(
        JsonElement element,
        string baseDirectory,
        List<string> trackedFiles,
        HashSet<string> visitedFiles)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, "$ref", StringComparison.Ordinal)
                    && prop.Value.ValueKind == JsonValueKind.String)
                {
                    string refVal = prop.Value.GetString()!;
                    if (!refVal.StartsWith('#') && !refVal.Contains("://", StringComparison.Ordinal))
                    {
                        int hash = refVal.IndexOf('#', StringComparison.Ordinal);
                        string filePart = hash >= 0 ? refVal[..hash] : refVal;
                        string candidate = Path.GetFullPath(Path.Combine(baseDirectory, filePart.Replace('/', Path.DirectorySeparatorChar)));
                        if (File.Exists(candidate) && visitedFiles.Add(candidate))
                        {
                            trackedFiles.Add(candidate);
                            try
                            {
                                using JsonDocument extDoc = JsonDocument.Parse(File.ReadAllText(candidate));
                                CollectRefsRecursive(extDoc.RootElement, Path.GetDirectoryName(candidate)!, trackedFiles, visitedFiles);
                            }
                            catch (JsonException)
                            {
                            }
                        }
                    }
                }
                else
                {
                    CollectRefsRecursive(prop.Value, baseDirectory, trackedFiles, visitedFiles);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectRefsRecursive(item, baseDirectory, trackedFiles, visitedFiles);
            }
        }
    }

    private static string ComputeFingerprint(
        GeneratorOptions options,
        IReadOnlyList<ResourceSchemaInput> inputs,
        IReadOnlyList<string> trackedFiles)
    {
        using IncrementalHash sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        void Append(string value)
        {
            byte[] bytes = Utf8NoBom.GetBytes(value);
            sha256.AppendData(bytes);
            sha256.AppendData([(byte)0]);
        }

        Append("v1");
        Append(options.RootNamespace);
        Append(options.ContextName ?? string.Empty);
        Append(options.MetadataType);
        Append(options.Layout.ToString());
        Append(options.FriendAssembly ? "1" : "0");

        foreach (ResourceSchemaInput input in inputs.OrderBy(static i => i.ResourceType, StringComparer.Ordinal))
        {
            Append(input.ResourceType);
            Append(input.NamespaceOverride ?? string.Empty);
            Append(input.ClassNameOverride ?? string.Empty);
            Append(input.MetadataTypeOverride ?? string.Empty);
            Append(input.DescriptionOverride ?? string.Empty);
            Append(input.SchemaJson);
        }

        foreach (string file in trackedFiles.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(static f => f, StringComparer.OrdinalIgnoreCase))
        {
            Append(file);
            if (File.Exists(file))
            {
                sha256.AppendData(File.ReadAllBytes(file));
            }
        }

        return Convert.ToHexString(sha256.GetHashAndReset());
    }
}

internal sealed record DscResourceGenStamp(
    [property: JsonPropertyName("fingerprint")] string Fingerprint,
    [property: JsonPropertyName("files")] IReadOnlyList<string> Files);

[JsonSerializable(typeof(DscResourceGenStamp))]
internal sealed partial class DscResourceGenBuildJsonContext : JsonSerializerContext;