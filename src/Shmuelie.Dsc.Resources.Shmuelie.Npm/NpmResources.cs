using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Npm;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Npm/NpmUserConfig</c> resource instance.
/// </summary>
public sealed record NpmUserConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for npm user <c>.npmrc</c> configuration.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Npm/NpmUserConfig";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Npm/NpmPackage</c> resource instance.
/// </summary>
public sealed record NpmPackageResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for globally installed npm packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Npm/NpmPackage";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Npm/NpmPackageList</c> resource instance.
/// </summary>
public sealed record NpmPackageListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched global npm packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Npm/NpmPackageList";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieNpmResourcesJsonSerializerContext.Default.NpmPackageListProperties);
    }
}