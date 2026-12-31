using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Copilot;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Copilot/CopilotPlugin</c> resource instance.
/// </summary>
public sealed record CopilotPluginResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Copilot CLI plugins.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Copilot/CopilotPlugin";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Copilot/CopilotMarketplace</c> resource instance.
/// </summary>
public sealed record CopilotMarketplaceResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Copilot CLI marketplaces.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Copilot/CopilotMarketplace";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Copilot/CopilotConfig</c> resource instance.
/// </summary>
public sealed record CopilotConfigResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for GitHub Copilot CLI configuration settings.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Copilot/CopilotConfig";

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
            : JsonSerializer.SerializeToElement(Properties, ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotConfigProperties);
    }
}
