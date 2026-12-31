using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.PowerShell/PSResourceRepository</c> resource instance.
/// </summary>
public sealed record PSResourceRepositoryResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for PSResourceGet repositories.</summary>
    public const string ResourceType = "Shmuelie.Dsc.PowerShell/PSResourceRepository";

    /// <summary>Initializes a new instance of the <see cref="PSResourceRepositoryResource"/> record.</summary>
    [SetsRequiredMembers]
    public PSResourceRepositoryResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the repository properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PSResourceRepositoryProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.PowerShell/SavePSResource</c> resource instance.
/// </summary>
public sealed record SavePSResourceResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for saving PowerShell modules via <c>Save-PSResource</c>.</summary>
    public const string ResourceType = "Shmuelie.Dsc.PowerShell/SavePSResource";

    /// <summary>Initializes a new instance of the <see cref="SavePSResourceResource"/> record.</summary>
    [SetsRequiredMembers]
    public SavePSResourceResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the module save properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavePSResourceProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePowerShellResourcesJsonSerializerContext.Default.SavePSResourceProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.PowerShell/PSResourceRepositoryList</c> resource instance.
/// </summary>
public sealed record PSResourceRepositoryListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched PSResourceGet repositories.</summary>
    public const string ResourceType = "Shmuelie.Dsc.PowerShell/PSResourceRepositoryList";

    /// <summary>Initializes a new instance of the <see cref="PSResourceRepositoryListResource"/> record.</summary>
    [SetsRequiredMembers]
    public PSResourceRepositoryListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched repository properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PSResourceRepositoryListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties);
    }
}