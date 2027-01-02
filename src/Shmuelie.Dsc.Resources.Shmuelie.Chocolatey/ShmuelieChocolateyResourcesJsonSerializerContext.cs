using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Chocolatey</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ChocoInstallerResource))]
[JsonSerializable(typeof(ChocoInstallerProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ChocoInstallerResource>))]
[JsonSerializable(typeof(ChocoShimResource))]
[JsonSerializable(typeof(ChocoShimProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ChocoShimResource>))]
public sealed partial class ShmuelieChocolateyResourcesJsonSerializerContext : JsonSerializerContext;