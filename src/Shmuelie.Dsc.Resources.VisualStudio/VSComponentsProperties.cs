using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.VisualStudio;

/// <summary>
/// Represents the properties of a <c>Microsoft.VisualStudio.DSC/VSComponents</c> resource instance.
/// </summary>
public sealed record VSComponentsProperties
{
    /// <summary>
    /// Gets the Visual Studio product identifier (for example, <c>Microsoft.VisualStudio.Product.Enterprise</c>).
    /// </summary>
    [JsonPropertyName("productId")]
    public required string ProductId { get; init; }

    /// <summary>
    /// Gets the Visual Studio release channel identifier (for example, <c>VisualStudio.17.Release</c>).
    /// </summary>
    [JsonPropertyName("channelId")]
    public required string ChannelId { get; init; }

    /// <summary>
    /// Gets the target Visual Studio installation directory, if specified.
    /// </summary>
    [JsonPropertyName("installationPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InstallationPath { get; init; }

    /// <summary>
    /// Gets the ordered list of workload or component identifiers to ensure, if specified.
    /// </summary>
    [JsonPropertyName("components")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Components { get; init; }

    /// <summary>
    /// Gets a value indicating whether recommended components should be included for selected workloads.
    /// </summary>
    [JsonPropertyName("includeRecommended")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IncludeRecommended { get; init; }

    /// <summary>
    /// Gets a value indicating whether the components should exist (<see langword="true"/>) or be removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the observed desired-state flag returned by <c>test</c> operations, if present.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }

    /// <summary>
    /// Gets diagnostic metadata returned inside the resource properties, if present.
    /// </summary>
    [JsonPropertyName("_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Metadata { get; init; }

    /// <inheritdoc/>
    public bool Equals(VSComponentsProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && StringComparer.Ordinal.Equals(InstallationPath, other.InstallationPath)
            && DscEquality.SequenceEquals(Components, other.Components)
            && IncludeRecommended == other.IncludeRecommended
            && Exist == other.Exist
            && InDesiredState == other.InDesiredState
            && DscEquality.NullableJsonElementEquals(Metadata, other.Metadata);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            ProductId is null ? 0 : StringComparer.Ordinal.GetHashCode(ProductId),
            ChannelId is null ? 0 : StringComparer.Ordinal.GetHashCode(ChannelId),
            InstallationPath is null ? 0 : StringComparer.Ordinal.GetHashCode(InstallationPath),
            DscEquality.GetSequenceHashCode(Components),
            IncludeRecommended,
            Exist,
            InDesiredState,
            DscEquality.GetNullableJsonElementHashCode(Metadata));
    }
}