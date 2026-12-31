using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/CopilotPlugin</c> resource instance.
/// </summary>
public sealed record CopilotPluginResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Copilot CLI plugins.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/CopilotPlugin";

    /// <summary>Initializes a new instance of the <see cref="CopilotPluginResource"/> record.</summary>
    [SetsRequiredMembers]
    public CopilotPluginResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Copilot plugin properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CopilotPluginProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/CopilotMarketplace</c> resource instance.
/// </summary>
public sealed record CopilotMarketplaceResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Copilot CLI marketplaces.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/CopilotMarketplace";

    /// <summary>Initializes a new instance of the <see cref="CopilotMarketplaceResource"/> record.</summary>
    [SetsRequiredMembers]
    public CopilotMarketplaceResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Copilot marketplace properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CopilotMarketplaceProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/UvTool</c> resource instance.
/// </summary>
public sealed record UvToolResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for <c>uv</c> Python tools.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/UvTool";

    /// <summary>Initializes a new instance of the <see cref="UvToolResource"/> record.</summary>
    [SetsRequiredMembers]
    public UvToolResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the <c>uv</c> tool properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UvToolProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/NuGetSource</c> resource instance.
/// </summary>
public sealed record NuGetSourceResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for NuGet package sources.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/NuGetSource";

    /// <summary>Initializes a new instance of the <see cref="NuGetSourceResource"/> record.</summary>
    [SetsRequiredMembers]
    public NuGetSourceResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the NuGet source properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NuGetSourceProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/PythonRuntime</c> resource instance.
/// </summary>
public sealed record PythonRuntimeResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for managed Python runtimes.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/PythonRuntime";

    /// <summary>Initializes a new instance of the <see cref="PythonRuntimeResource"/> record.</summary>
    [SetsRequiredMembers]
    public PythonRuntimeResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Python runtime properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PythonRuntimeProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/ClaudeMcpServers</c> resource instance.
/// </summary>
public sealed record ClaudeMcpServersResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Claude Code MCP servers.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/ClaudeMcpServers";

    /// <summary>Initializes a new instance of the <see cref="ClaudeMcpServersResource"/> record.</summary>
    [SetsRequiredMembers]
    public ClaudeMcpServersResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Claude MCP servers properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ClaudeMcpServersProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.ClaudeMcpServersProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/VsCodeUserProfile</c> resource instance.
/// </summary>
public sealed record VsCodeUserProfileResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for VS Code user data profiles.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/VsCodeUserProfile";

    /// <summary>Initializes a new instance of the <see cref="VsCodeUserProfileResource"/> record.</summary>
    [SetsRequiredMembers]
    public VsCodeUserProfileResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the VS Code user profile properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VsCodeUserProfileProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.VsCodeUserProfileProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/EdgeLocalStateFlags</c> resource instance.
/// </summary>
public sealed record EdgeLocalStateFlagsResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Microsoft Edge Local State flags.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/EdgeLocalStateFlags";

    /// <summary>Initializes a new instance of the <see cref="EdgeLocalStateFlagsResource"/> record.</summary>
    [SetsRequiredMembers]
    public EdgeLocalStateFlagsResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Edge Local State flags properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EdgeLocalStateFlagsProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.EdgeLocalStateFlagsProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/NpmUserConfig</c> resource instance.
/// </summary>
public sealed record NpmUserConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for npm user <c>.npmrc</c> configuration.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/NpmUserConfig";

    /// <summary>Initializes a new instance of the <see cref="NpmUserConfigResource"/> record.</summary>
    [SetsRequiredMembers]
    public NpmUserConfigResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the npm user config properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NpmUserConfigProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmUserConfigProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/GitHubCliConfig</c> resource instance.
/// </summary>
public sealed record GitHubCliConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI configuration settings.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/GitHubCliConfig";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliConfigProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/GitHubCliExtension</c> resource instance.
/// </summary>
public sealed record GitHubCliExtensionResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI extensions.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/GitHubCliExtension";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliExtensionProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/GitHubCliAlias</c> resource instance.
/// </summary>
public sealed record GitHubCliAliasResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI aliases.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/GitHubCliAlias";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliAliasProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/GitHubCliGitCredential</c> resource instance.
/// </summary>
public sealed record GitHubCliGitCredentialResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub CLI Git credential helper configuration.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/GitHubCliGitCredential";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubCliGitCredentialProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/NpmPackage</c> resource instance.
/// </summary>
public sealed record NpmPackageResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for globally installed npm packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/NpmPackage";

    /// <summary>Initializes a new instance of the <see cref="NpmPackageResource"/> record.</summary>
    [SetsRequiredMembers]
    public NpmPackageResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the npm package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NpmPackageProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/PipPackage</c> resource instance.
/// </summary>
public sealed record PipPackageResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Python pip packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/PipPackage";

    /// <summary>Initializes a new instance of the <see cref="PipPackageResource"/> record.</summary>
    [SetsRequiredMembers]
    public PipPackageResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the pip package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PipPackageProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/CopilotConfig</c> resource instance.
/// </summary>
public sealed record CopilotConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub Copilot CLI configuration settings.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/CopilotConfig";

    /// <summary>Initializes a new instance of the <see cref="CopilotConfigResource"/> record.</summary>
    [SetsRequiredMembers]
    public CopilotConfigResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Copilot CLI config properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CopilotConfigProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/GitHubReleaseAsset</c> resource instance.
/// </summary>
public sealed record GitHubReleaseAssetResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub Release asset downloads.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/GitHubReleaseAsset";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.GitHubReleaseAssetProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/PipPackageList</c> resource instance.
/// </summary>
public sealed record PipPackageListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched pip packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/PipPackageList";

    /// <summary>Initializes a new instance of the <see cref="PipPackageListResource"/> record.</summary>
    [SetsRequiredMembers]
    public PipPackageListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched pip package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PipPackageListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.PipPackageListProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/UvToolList</c> resource instance.
/// </summary>
public sealed record UvToolListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched <c>uv</c> CLI tools.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/UvToolList";

    /// <summary>Initializes a new instance of the <see cref="UvToolListResource"/> record.</summary>
    [SetsRequiredMembers]
    public UvToolListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched <c>uv</c> tool properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UvToolListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolListProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.DevTools/NpmPackageList</c> resource instance.
/// </summary>
public sealed record NpmPackageListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched global npm packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.DevTools/NpmPackageList";

    /// <summary>Initializes a new instance of the <see cref="NpmPackageListResource"/> record.</summary>
    [SetsRequiredMembers]
    public NpmPackageListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched npm package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NpmPackageListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmuelieDevToolsResourcesJsonSerializerContext.Default.NpmPackageListProperties);
    }
}