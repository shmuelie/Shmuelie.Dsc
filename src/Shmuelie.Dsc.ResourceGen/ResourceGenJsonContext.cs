using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> used by <c>Shmuelie.Dsc.ResourceGen</c> for NativeAOT-safe JSON parsing and output.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    WriteIndented = true,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GeneratorManifest))]
[JsonSerializable(typeof(ManifestResourceEntry))]
[JsonSerializable(typeof(OutputLayout))]
[JsonSerializable(typeof(StdoutOutputFormat))]
[JsonSerializable(typeof(StdoutJsonBundle))]
[JsonSerializable(typeof(GeneratedFile))]
[JsonSerializable(typeof(DscResourceListEntry))]
[JsonSerializable(typeof(IReadOnlyList<DscResourceListEntry>))]
internal sealed partial class ResourceGenJsonContext : JsonSerializerContext;
