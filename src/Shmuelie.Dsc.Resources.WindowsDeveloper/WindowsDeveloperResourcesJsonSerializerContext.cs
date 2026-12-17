using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WindowsDeveloper;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.Windows.Developer</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DeveloperModeResource))]
[JsonSerializable(typeof(DeveloperModeProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<DeveloperModeResource>))]
[JsonSerializable(typeof(EnableDarkModeResource))]
[JsonSerializable(typeof(EnableDarkModeProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<EnableDarkModeResource>))]
[JsonSerializable(typeof(ShowSecondsInClockResource))]
[JsonSerializable(typeof(ShowSecondsInClockProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<ShowSecondsInClockResource>))]
[JsonSerializable(typeof(WindowsExplorerResource))]
[JsonSerializable(typeof(WindowsExplorerProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<WindowsExplorerResource>))]
public sealed partial class WindowsDeveloperResourcesJsonSerializerContext : JsonSerializerContext;