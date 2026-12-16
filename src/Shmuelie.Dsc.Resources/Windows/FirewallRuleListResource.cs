using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a built-in <c>Microsoft.Windows/FirewallRuleList</c> resource instance.
/// </summary>
public sealed record FirewallRuleListResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for FirewallRuleList.
    /// </summary>
    public const string ResourceType = "Microsoft.Windows/FirewallRuleList";

    /// <summary>
    /// Initializes a new instance of the <see cref="FirewallRuleListResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public FirewallRuleListResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the FirewallRuleList properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FirewallRuleListProperties? Properties { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, DscBuiltinResourcesJsonSerializerContext.Default.FirewallRuleListProperties);
    }
}