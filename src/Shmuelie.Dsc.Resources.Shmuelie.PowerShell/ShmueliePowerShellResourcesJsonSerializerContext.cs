using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.PowerShell</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(PSResourceRepositoryResource))]
[JsonSerializable(typeof(PSResourceRepositoryProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PSResourceRepositoryResource>))]
[JsonSerializable(typeof(PSResourceRepositoryListResource))]
[JsonSerializable(typeof(PSResourceRepositoryListProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PSResourceRepositoryListResource>))]
[JsonSerializable(typeof(SavePSResourceResource))]
[JsonSerializable(typeof(SavePSResourceProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<SavePSResourceResource>))]
public sealed partial class ShmueliePowerShellResourcesJsonSerializerContext : JsonSerializerContext;