using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Transitional;

/// <summary>
/// Represents the properties of a <c>Microsoft.DSC.Transitional/WindowsPowerShellScript</c> resource instance.
/// </summary>
public sealed record WindowsPowerShellScriptProperties
{
    /// <summary>
    /// Gets the Windows PowerShell 5.1 script executed during <c>get</c>, if specified.
    /// </summary>
    [JsonPropertyName("getScript")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? GetScript { get; init; }

    /// <summary>
    /// Gets the Windows PowerShell 5.1 script executed during <c>set</c>, if specified.
    /// </summary>
    [JsonPropertyName("setScript")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SetScript { get; init; }

    /// <summary>
    /// Gets the Windows PowerShell 5.1 script executed during <c>test</c>, if specified.
    /// </summary>
    [JsonPropertyName("testScript")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TestScript { get; init; }

    /// <summary>
    /// Gets the optional JSON input data passed to the script parameter.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Input { get; init; }

    /// <summary>
    /// Gets the array of output values emitted by the script, if present.
    /// </summary>
    [JsonPropertyName("output")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<JsonElement>? Output { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource was in the desired state during <c>test</c>, if present.
    /// </summary>
    [JsonPropertyName("_inDesiredState")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? InDesiredState { get; init; }

    /// <inheritdoc/>
    public bool Equals(WindowsPowerShellScriptProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(GetScript, other.GetScript, StringComparison.Ordinal)
            && string.Equals(SetScript, other.SetScript, StringComparison.Ordinal)
            && string.Equals(TestScript, other.TestScript, StringComparison.Ordinal)
            && DscEquality.NullableJsonElementEquals(Input, other.Input)
            && DscEquality.JsonSequenceEquals(Output, other.Output)
            && InDesiredState == other.InDesiredState;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            GetScript is null ? 0 : StringComparer.Ordinal.GetHashCode(GetScript),
            SetScript is null ? 0 : StringComparer.Ordinal.GetHashCode(SetScript),
            TestScript is null ? 0 : StringComparer.Ordinal.GetHashCode(TestScript),
            DscEquality.GetNullableJsonElementHashCode(Input),
            DscEquality.GetJsonSequenceHashCode(Output),
            InDesiredState);
    }
}