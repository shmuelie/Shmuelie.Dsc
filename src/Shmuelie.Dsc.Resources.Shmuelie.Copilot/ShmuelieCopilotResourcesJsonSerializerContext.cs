using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Copilot;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Copilot</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(CopilotPluginResource))]
[JsonSerializable(typeof(CopilotPluginProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<CopilotPluginResource>))]
[JsonSerializable(typeof(CopilotMarketplaceResource))]
[JsonSerializable(typeof(CopilotMarketplaceProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<CopilotMarketplaceResource>))]
[JsonSerializable(typeof(CopilotConfigResource))]
[JsonSerializable(typeof(CopilotConfigProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<CopilotConfigResource>))]
public sealed partial class ShmuelieCopilotResourcesJsonSerializerContext : JsonSerializerContext;
