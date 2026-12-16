using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Appx;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.Appx</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(AppxPackageResource))]
[JsonSerializable(typeof(AppxPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<AppxPackageResource>))]
public sealed partial class AppxResourcesJsonSerializerContext : JsonSerializerContext;