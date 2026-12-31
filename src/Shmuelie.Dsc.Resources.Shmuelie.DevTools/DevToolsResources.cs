using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.DevTools;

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
