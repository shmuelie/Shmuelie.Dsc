using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Dsc;

/// <summary>
/// Represents a built-in <c>Microsoft.DSC/Assertion</c> resource instance whose <see cref="Properties"/> holds a nested <see cref="DscConfigurationDocument"/>.
/// </summary>
public sealed record DscAssertionResource : DscConfigurationResourceBase
{
    /// <summary>
    /// The canonical DSC resource type identifier for an assertion group resource.
    /// </summary>
    public const string ResourceType = "Microsoft.DSC/Assertion";

    /// <summary>
    /// Initializes a new instance of the <see cref="DscAssertionResource"/> record with <see cref="DscConfigurationResourceBase.Type"/> set to <see cref="ResourceType"/>.
    /// </summary>
    [SetsRequiredMembers]
    public DscAssertionResource()
    {
        Type = ResourceType;
    }

    /// <summary>
    /// Gets the nested configuration document declared as assertion <c>properties</c>, if present.
    /// </summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscConfigurationDocument? Properties { get; init; }

    /// <summary>
    /// Gets nested child resources declared directly under <c>resources</c>, if present.
    /// </summary>
    [JsonPropertyName("resources")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscConfigurationResource>? Resources { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this assertion resource, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscAssertionResource? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return base.Equals(other)
            && EqualityComparer<DscConfigurationDocument?>.Default.Equals(Properties, other.Properties)
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && EqualityComparer<DscMetadata?>.Default.Equals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            base.GetHashCode(),
            Properties,
            DscEquality.GetSequenceHashCode(Resources),
            Metadata);
    }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, DscJsonSerializerContext.Default.DscConfigurationDocument);
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<DscConfigurationResourceBase>? GetResources()
    {
        return Resources;
    }
}