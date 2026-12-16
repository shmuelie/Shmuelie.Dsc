using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.PSResourceGet;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.PowerShell.PSResourceGet</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(PSResourceListResource))]
[JsonSerializable(typeof(PSResourceListProperties))]
[JsonSerializable(typeof(PSResourceEntry))]
[JsonSerializable(typeof(PSResourceScope))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PSResourceListResource>))]
public sealed partial class PSResourceGetResourcesJsonSerializerContext : JsonSerializerContext;