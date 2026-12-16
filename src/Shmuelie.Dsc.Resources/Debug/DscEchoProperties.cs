using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Debug;

/// <summary>
/// Represents the properties of a <c>Microsoft.DSC.Debug/Echo</c> resource instance.
/// </summary>
public sealed record DscEchoProperties
{
    /// <summary>
    /// Gets the JSON value echoed back by the resource.
    /// </summary>
    [JsonPropertyName("output")]
    public required JsonElement Output { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscEchoProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.JsonElementEquals(Output, other.Output);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return DscEquality.GetJsonElementHashCode(Output);
    }
}