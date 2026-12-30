using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Git;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Git</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GitRepositoryResource))]
[JsonSerializable(typeof(GitRepositoryProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitRepositoryResource>))]
public sealed partial class ShmuelieGitResourcesJsonSerializerContext : JsonSerializerContext;