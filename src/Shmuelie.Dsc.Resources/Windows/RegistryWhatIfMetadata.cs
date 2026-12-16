using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the read-only <c>_metadata</c> payload returned by <c>Microsoft.Windows/Registry</c> during what-if operations.
/// </summary>
public sealed record RegistryWhatIfMetadata
{
    /// <summary>
    /// Gets the messages describing what-if registry changes, if present.
    /// </summary>
    [JsonPropertyName("whatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? WhatIf { get; init; }

    /// <inheritdoc/>
    public bool Equals(RegistryWhatIfMetadata? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.SequenceEquals(WhatIf, other.WhatIf);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return DscEquality.GetSequenceHashCode(WhatIf);
    }
}