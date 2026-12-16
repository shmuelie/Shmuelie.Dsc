using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Transitional;

/// <summary>
/// Represents a built-in <c>Microsoft.DSC.Transitional/WindowsPowerShellScript</c> resource instance.
/// </summary>
public sealed record WindowsPowerShellScriptResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for WindowsPowerShellScript.
    /// </summary>
    public const string ResourceType = "Microsoft.DSC.Transitional/WindowsPowerShellScript";

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowsPowerShellScriptResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public WindowsPowerShellScriptResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the WindowsPowerShellScript properties, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WindowsPowerShellScriptProperties? Properties { get; init; }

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
            : JsonSerializer.SerializeToElement(Properties, DscBuiltinResourcesJsonSerializerContext.Default.WindowsPowerShellScriptProperties);
    }
}