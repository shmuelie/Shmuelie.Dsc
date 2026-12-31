using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.GitHub;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.GitHub/GitHubCliConfig</c> resource instance.
/// </summary>
public sealed record GitHubCliConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI configuration settings.</summary>
    public const string ResourceType = "Shmuelie.Dsc.GitHub/GitHubCliConfig";

    /// <summary>Initializes a new instance of the <see cref="GitHubCliConfigResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitHubCliConfigResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the GitHub CLI config properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitHubCliConfigProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.GitHub/GitHubCliExtension</c> resource instance.
/// </summary>
public sealed record GitHubCliExtensionResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI extensions.</summary>
    public const string ResourceType = "Shmuelie.Dsc.GitHub/GitHubCliExtension";

    /// <summary>Initializes a new instance of the <see cref="GitHubCliExtensionResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitHubCliExtensionResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the GitHub CLI extension properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitHubCliExtensionProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.GitHub/GitHubCliAlias</c> resource instance.
/// </summary>
public sealed record GitHubCliAliasResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI aliases.</summary>
    public const string ResourceType = "Shmuelie.Dsc.GitHub/GitHubCliAlias";

    /// <summary>Initializes a new instance of the <see cref="GitHubCliAliasResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitHubCliAliasResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the GitHub CLI alias properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitHubCliAliasProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.GitHub/GitHubCliGitCredential</c> resource instance.
/// </summary>
public sealed record GitHubCliGitCredentialResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI Git credential helper configuration.</summary>
    public const string ResourceType = "Shmuelie.Dsc.GitHub/GitHubCliGitCredential";

    /// <summary>Initializes a new instance of the <see cref="GitHubCliGitCredentialResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitHubCliGitCredentialResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the GitHub CLI Git credential properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitHubCliGitCredentialProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.GitHub/GitHubReleaseAsset</c> resource instance.
/// </summary>
public sealed record GitHubReleaseAssetResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub Release asset downloads.</summary>
    public const string ResourceType = "Shmuelie.Dsc.GitHub/GitHubReleaseAsset";

    /// <summary>Initializes a new instance of the <see cref="GitHubReleaseAssetResource"/> record.</summary>
    [SetsRequiredMembers]
    public GitHubReleaseAssetResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the GitHub Release asset properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GitHubReleaseAssetProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieGitHubResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);
    }
}
