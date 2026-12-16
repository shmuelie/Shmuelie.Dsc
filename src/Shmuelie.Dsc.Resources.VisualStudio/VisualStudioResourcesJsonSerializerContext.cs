using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.VisualStudio;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.VisualStudio.DSC</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(VSComponentsResource))]
[JsonSerializable(typeof(VSComponentsProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VSComponentsResource>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
public sealed partial class VisualStudioResourcesJsonSerializerContext : JsonSerializerContext;