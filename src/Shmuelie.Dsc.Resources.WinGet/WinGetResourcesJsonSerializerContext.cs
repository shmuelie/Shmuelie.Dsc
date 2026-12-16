using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WinGet;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.WinGet</c> DSC resource and metadata types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DscWinGetMetadata))]
[JsonSerializable(typeof(WinGetPackageResource))]
[JsonSerializable(typeof(WinGetPackageProperties))]
[JsonSerializable(typeof(WinGetInstallMode))]
[JsonSerializable(typeof(WinGetMatchOption))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<WinGetPackageResource>))]
public sealed partial class WinGetResourcesJsonSerializerContext : JsonSerializerContext;