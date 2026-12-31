using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.GitHub;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.GitHub</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(GitHubCliConfigResource))]
[JsonSerializable(typeof(GitHubCliConfigProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitHubCliConfigResource>))]
[JsonSerializable(typeof(GitHubCliExtensionResource))]
[JsonSerializable(typeof(GitHubCliExtensionProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitHubCliExtensionResource>))]
[JsonSerializable(typeof(GitHubCliAliasResource))]
[JsonSerializable(typeof(GitHubCliAliasProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitHubCliAliasResource>))]
[JsonSerializable(typeof(GitHubCliGitCredentialResource))]
[JsonSerializable(typeof(GitHubCliGitCredentialProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitHubCliGitCredentialResource>))]
[JsonSerializable(typeof(GitHubReleaseAssetResource))]
[JsonSerializable(typeof(GitHubReleaseAssetProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<GitHubReleaseAssetResource>))]
public sealed partial class ShmuelieGitHubResourcesJsonSerializerContext : JsonSerializerContext;
