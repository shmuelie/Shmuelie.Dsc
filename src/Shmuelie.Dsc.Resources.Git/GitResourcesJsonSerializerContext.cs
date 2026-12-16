using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Git;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Microsoft.Git</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GitCloneResource))]
[JsonSerializable(typeof(GitCloneProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitCloneResource>))]
public sealed partial class GitResourcesJsonSerializerContext : JsonSerializerContext;