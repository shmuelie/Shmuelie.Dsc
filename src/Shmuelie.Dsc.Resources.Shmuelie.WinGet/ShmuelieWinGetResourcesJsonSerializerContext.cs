using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.WinGet;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.WinGet</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(WinGetPinResource))]
[JsonSerializable(typeof(WinGetPinProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<WinGetPinResource>))]
public sealed partial class ShmuelieWinGetResourcesJsonSerializerContext : JsonSerializerContext;