using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.DevTools</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(UvToolResource))]
[JsonSerializable(typeof(UvToolProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<UvToolResource>))]
[JsonSerializable(typeof(NuGetSourceResource))]
[JsonSerializable(typeof(NuGetSourceProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<NuGetSourceResource>))]
[JsonSerializable(typeof(PythonRuntimeResource))]
[JsonSerializable(typeof(PythonRuntimeProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PythonRuntimeResource>))]
[JsonSerializable(typeof(ClaudeMcpServersResource))]
[JsonSerializable(typeof(ClaudeMcpServersProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ClaudeMcpServersResource>))]
[JsonSerializable(typeof(VsCodeUserProfileResource))]
[JsonSerializable(typeof(VsCodeUserProfileProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsCodeUserProfileResource>))]
[JsonSerializable(typeof(EdgeLocalStateFlagsResource))]
[JsonSerializable(typeof(EdgeLocalStateFlagsProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<EdgeLocalStateFlagsResource>))]
[JsonSerializable(typeof(NpmUserConfigResource))]
[JsonSerializable(typeof(NpmUserConfigProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<NpmUserConfigResource>))]
[JsonSerializable(typeof(NpmPackageResource))]
[JsonSerializable(typeof(NpmPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<NpmPackageResource>))]
[JsonSerializable(typeof(PipPackageResource))]
[JsonSerializable(typeof(PipPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PipPackageResource>))]
[JsonSerializable(typeof(PipPackageListResource))]
[JsonSerializable(typeof(PipPackageListProperties))]
[JsonSerializable(typeof(PipPackageListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PipPackageListResource>))]
[JsonSerializable(typeof(UvToolListResource))]
[JsonSerializable(typeof(UvToolListProperties))]
[JsonSerializable(typeof(UvToolListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<UvToolListResource>))]
[JsonSerializable(typeof(NpmPackageListResource))]
[JsonSerializable(typeof(NpmPackageListProperties))]
[JsonSerializable(typeof(NpmPackageListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<NpmPackageListResource>))]
public sealed partial class ShmuelieDevToolsResourcesJsonSerializerContext : JsonSerializerContext;