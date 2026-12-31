using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DotNet;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.DotNet</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DotNetToolResource))]
[JsonSerializable(typeof(DotNetToolProperties))]
[JsonSerializable(typeof(DotNetToolEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<DotNetToolResource>))]
public sealed partial class ShmuelieDotNetResourcesJsonSerializerContext : JsonSerializerContext;