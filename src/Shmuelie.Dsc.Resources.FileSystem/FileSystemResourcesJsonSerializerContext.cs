using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.FileSystem;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.Filesystem.File</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(FileContentResource))]
[JsonSerializable(typeof(FileContentProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<FileContentResource>))]
public sealed partial class FileSystemResourcesJsonSerializerContext : JsonSerializerContext;