using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.VisualStudio</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(VsSettingsResource))]
[JsonSerializable(typeof(VsSettingsProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsSettingsResource>))]
[JsonSerializable(typeof(VsExtensionResource))]
[JsonSerializable(typeof(VsExtensionProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsExtensionResource>))]
[JsonSerializable(typeof(VsExtensionListResource))]
[JsonSerializable(typeof(VsExtensionListProperties))]
[JsonSerializable(typeof(VsExtensionListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsExtensionListResource>))]
[JsonSerializable(typeof(VsComponentsResource))]
[JsonSerializable(typeof(VsComponentsProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsComponentsResource>))]
[JsonSerializable(typeof(VsInstanceResource))]
[JsonSerializable(typeof(VsInstanceProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsInstanceResource>))]
public sealed partial class ShmuelieVisualStudioResourcesJsonSerializerContext : JsonSerializerContext;