using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Store;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Store</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(StoreAppResource))]
[JsonSerializable(typeof(StoreAppProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<StoreAppResource>))]
[JsonSerializable(typeof(StoreAppUpdatesResource))]
[JsonSerializable(typeof(StoreAppUpdatesProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<StoreAppUpdatesResource>))]
public sealed partial class ShmuelieStoreResourcesJsonSerializerContext : JsonSerializerContext;