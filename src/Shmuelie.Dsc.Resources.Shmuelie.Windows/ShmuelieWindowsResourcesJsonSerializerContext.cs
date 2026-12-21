using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Windows;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Windows</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(RegistryJsonStringResource))]
[JsonSerializable(typeof(RegistryJsonStringProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<RegistryJsonStringResource>))]
[JsonSerializable(typeof(ScheduledTaskResource))]
[JsonSerializable(typeof(ScheduledTaskProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ScheduledTaskResource>))]
[JsonSerializable(typeof(LocalGroupMemberResource))]
[JsonSerializable(typeof(LocalGroupMemberProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<LocalGroupMemberResource>))]
[JsonSerializable(typeof(VsSettingsResource))]
[JsonSerializable(typeof(VsSettingsProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<VsSettingsResource>))]
public sealed partial class ShmuelieWindowsResourcesJsonSerializerContext : JsonSerializerContext;