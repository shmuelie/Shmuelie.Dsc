using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.FileSystem;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.FileSystem</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DirectoryResource))]
[JsonSerializable(typeof(DirectoryProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<DirectoryResource>))]
[JsonSerializable(typeof(FileCopyResource))]
[JsonSerializable(typeof(FileCopyProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<FileCopyResource>))]
[JsonSerializable(typeof(SymbolicLinkResource))]
[JsonSerializable(typeof(SymbolicLinkProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<SymbolicLinkResource>))]
[JsonSerializable(typeof(TextFileResource))]
[JsonSerializable(typeof(TextFileProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<TextFileResource>))]
public sealed partial class ShmuelieFileSystemResourcesJsonSerializerContext : JsonSerializerContext;