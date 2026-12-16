using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WinGet;

/// <summary>
/// Represents the <c>winget</c> metadata block nested inside a resource's <c>metadata</c> object.
/// </summary>
public sealed record DscWinGetMetadata
{
    /// <summary>
    /// Gets the security context requested for WinGet execution, if specified.
    /// </summary>
    [JsonPropertyName("securityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? SecurityContext { get; init; }

    /// <summary>
    /// Gets or sets additional custom WinGet metadata properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscWinGetMetadata? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && SecurityContext == other.SecurityContext
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            SecurityContext,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}