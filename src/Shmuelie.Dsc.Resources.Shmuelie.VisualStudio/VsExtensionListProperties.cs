using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.VisualStudio;

/// <summary>Represents an extension in an inline Visual Studio extension list.</summary>
public sealed record VsExtensionListEntry
{
    /// <summary>Gets the VSIX manifest identity.</summary>
    [JsonPropertyName("vsixId")]
    [DscSchemaProperty(MinLength = 1)]
    public required string VsixId { get; init; }

    /// <summary>Gets the optional Marketplace publisher.extensionName.</summary>
    [JsonPropertyName("marketplaceName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MarketplaceName { get; init; }

    /// <summary>Gets the optional local VSIX path or download URL.</summary>
    [JsonPropertyName("vsixPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VsixPath { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsExtensionListEntry? other) =>
        ReferenceEquals(this, other) || (other is not null
            && StringComparer.Ordinal.Equals(VsixId, other.VsixId)
            && StringComparer.Ordinal.Equals(MarketplaceName, other.MarketplaceName)
            && StringComparer.Ordinal.Equals(VsixPath, other.VsixPath));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(
        VsixId is null ? 0 : StringComparer.Ordinal.GetHashCode(VsixId),
        MarketplaceName is null ? 0 : StringComparer.Ordinal.GetHashCode(MarketplaceName),
        VsixPath is null ? 0 : StringComparer.Ordinal.GetHashCode(VsixPath));
}

/// <summary>Represents a manifest or inline batch of Visual Studio extensions.</summary>
[DscResourceSchema(Title = "VsExtensionList", Description = "Manages a .vsext manifest or inline extension list across matching Visual Studio instances.")]
public sealed partial record VsExtensionListProperties
{
    /// <summary>Gets the optional path to a standard Visual Studio .vsext JSON manifest.</summary>
    [JsonPropertyName("vsextPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VsextPath { get; init; }

    /// <summary>Gets the optional inline batch, merged with the manifest by VSIX identity.</summary>
    [JsonPropertyName("extensions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<VsExtensionListEntry>? Extensions { get; init; }

    /// <summary>Gets the optional Visual Studio product selector.</summary>
    [JsonPropertyName("productId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProductId { get; init; }

    /// <summary>Gets an exact channel ID or major-version prefix such as 18.</summary>
    [JsonPropertyName("channelId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChannelId { get; init; }

    /// <summary>Gets whether to converge all matching side-by-side instances (defaults to true).</summary>
    [JsonPropertyName("allInstances")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? AllInstances { get; init; }

    /// <summary>Gets whether the extensions should be installed (defaults to true).</summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <summary>Gets the matching target instance IDs.</summary>
    [JsonPropertyName("targetInstanceIds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? TargetInstanceIds { get; init; }

    /// <summary>Gets identities missing from any target, or still installed when removal is desired.</summary>
    [JsonPropertyName("missingExtensions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public IReadOnlyList<string>? MissingExtensions { get; init; }

    /// <summary>Gets the number of installed instance-extension pairs.</summary>
    [JsonPropertyName("installedCount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(ReadOnly = true)]
    public int? InstalledCount { get; init; }

    /// <inheritdoc/>
    public bool Equals(VsExtensionListProperties? other) =>
        ReferenceEquals(this, other) || (other is not null
            && StringComparer.Ordinal.Equals(VsextPath, other.VsextPath)
            && VisualStudioListEquality.Equals(Extensions, other.Extensions)
            && StringComparer.Ordinal.Equals(ProductId, other.ProductId)
            && StringComparer.Ordinal.Equals(ChannelId, other.ChannelId)
            && AllInstances == other.AllInstances
            && Exist == other.Exist
            && VisualStudioListEquality.Equals(TargetInstanceIds, other.TargetInstanceIds)
            && VisualStudioListEquality.Equals(MissingExtensions, other.MissingExtensions)
            && InstalledCount == other.InstalledCount);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(VsextPath, StringComparer.Ordinal);
        VisualStudioListEquality.Add(ref hash, Extensions);
        hash.Add(ProductId, StringComparer.Ordinal);
        hash.Add(ChannelId, StringComparer.Ordinal);
        hash.Add(AllInstances);
        hash.Add(Exist);
        VisualStudioListEquality.Add(ref hash, TargetInstanceIds);
        VisualStudioListEquality.Add(ref hash, MissingExtensions);
        hash.Add(InstalledCount);
        return hash.ToHashCode();
    }
}

internal static class VisualStudioListEquality
{
    internal static bool Equals<T>(IReadOnlyList<T>? left, IReadOnlyList<T>? right) =>
        ReferenceEquals(left, right) || (left is not null && right is not null && left.SequenceEqual(right));

    internal static void Add<T>(ref HashCode hash, IReadOnlyList<T>? items)
    {
        hash.Add(items?.Count);
        if (items is not null)
        {
            foreach (T item in items)
            {
                hash.Add(item);
            }
        }
    }
}