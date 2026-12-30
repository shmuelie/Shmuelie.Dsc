using System.ComponentModel;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.WinGet;

/// <summary>
/// Represents the properties of a <c>Shmuelie.Dsc.WinGet/WinGetPin</c> resource instance.
/// </summary>
[DscResourceSchema(Title = "WinGetPin", Description = "Manages a Windows Package Manager (winget) package pin.")]
public sealed partial record WinGetPinProperties
{
    /// <summary>
    /// Gets the exact WinGet package identifier (for example <c>Git.Git</c>).
    /// </summary>
    [JsonPropertyName("id")]
    [DscSchemaProperty(MinLength = 1)]
    public required string Id { get; init; }

    /// <summary>
    /// Gets the WinGet source name (defaults to <c>winget</c>).
    /// </summary>
    [JsonPropertyName("source")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    [DefaultValue("winget")]
    public string? Source { get; init; }

    /// <summary>
    /// Gets the WinGet pin mode (<c>Pinning</c>, <c>Blocking</c>, or <c>Gating</c>; defaults to <c>Pinning</c>).
    /// </summary>
    [JsonPropertyName("pinType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(AllowedValues = ["Pinning", "Blocking", "Gating"])]
    [DefaultValue("Pinning")]
    public string? PinType { get; init; }

    /// <summary>
    /// Gets the gating version pattern (for example <c>1.2.*</c>), required when <see cref="PinType"/> is <c>Gating</c>.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DscSchemaProperty(MinLength = 1)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets a value indicating whether to pin only an installed package match (<c>--installed</c>; defaults to <see langword="false"/>).
    /// </summary>
    [JsonPropertyName("installed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(false)]
    public bool? Installed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the pin should exist (<see langword="true"/>, default) or be removed (<see langword="false"/>).
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [DefaultValue(true)]
    public bool? Exist { get; init; }

    /// <inheritdoc/>
    public bool Equals(WinGetPinProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && StringComparer.Ordinal.Equals(Id, other.Id)
            && StringComparer.Ordinal.Equals(Source, other.Source)
            && StringComparer.Ordinal.Equals(PinType, other.PinType)
            && StringComparer.Ordinal.Equals(Version, other.Version)
            && Installed == other.Installed
            && Exist == other.Exist;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Id is null ? 0 : StringComparer.Ordinal.GetHashCode(Id),
            Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source),
            PinType is null ? 0 : StringComparer.Ordinal.GetHashCode(PinType),
            Version is null ? 0 : StringComparer.Ordinal.GetHashCode(Version),
            Installed,
            Exist);
    }
}