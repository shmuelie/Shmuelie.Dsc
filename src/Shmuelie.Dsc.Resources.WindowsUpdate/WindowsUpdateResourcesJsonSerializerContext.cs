using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.WindowsUpdate;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.Windows/UpdateList</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(UpdateListResource))]
[JsonSerializable(typeof(UpdateListProperties))]
[JsonSerializable(typeof(WindowsUpdateEntry))]
[JsonSerializable(typeof(WindowsUpdateEntryMetadata))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<UpdateListResource>))]
public sealed partial class WindowsUpdateResourcesJsonSerializerContext : JsonSerializerContext;