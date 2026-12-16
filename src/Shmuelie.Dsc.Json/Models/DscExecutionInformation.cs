using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents DSC operation timing, context, and version metadata.
/// </summary>
public sealed record DscExecutionInformation
{
    /// <summary>
    /// Gets the ISO 8601 duration string reported for the operation, if present.
    /// </summary>
    [JsonPropertyName("duration")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Duration { get; init; }

    /// <summary>
    /// Gets the start timestamp reported for the operation, if present.
    /// </summary>
    [JsonPropertyName("startDatetime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? StartDatetime { get; init; }

    /// <summary>
    /// Gets the end timestamp reported for the operation, if present.
    /// </summary>
    [JsonPropertyName("endDatetime")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? EndDatetime { get; init; }

    /// <summary>
    /// Gets the execution mode, if present.
    /// </summary>
    [JsonPropertyName("executionType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionKind? ExecutionType { get; init; }

    /// <summary>
    /// Gets the DSC operation performed, if present.
    /// </summary>
    [JsonPropertyName("operation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscOperation? Operation { get; init; }

    /// <summary>
    /// Gets the list of restart requirements reported by resources, if present.
    /// </summary>
    [JsonPropertyName("restartRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscRestartRequired>? RestartRequired { get; init; }

    /// <summary>
    /// Gets copy-loop context for resources expanded from copy loops, if present.
    /// </summary>
    [JsonPropertyName("copyLoops")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? CopyLoops { get; init; }

    /// <summary>
    /// Gets the security context used for the configuration operation, if present.
    /// </summary>
    [JsonPropertyName("securityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? SecurityContext { get; init; }

    /// <summary>
    /// Gets the semantic version string of DSC, if present.
    /// </summary>
    [JsonPropertyName("version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; init; }

    /// <summary>
    /// Gets what-if execution details or indicator when present.
    /// </summary>
    [JsonPropertyName("whatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? WhatIf { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscExecutionInformation? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Duration, other.Duration, StringComparison.Ordinal)
            && Nullable.Equals(StartDatetime, other.StartDatetime)
            && Nullable.Equals(EndDatetime, other.EndDatetime)
            && ExecutionType == other.ExecutionType
            && Operation == other.Operation
            && DscEquality.SequenceEquals(RestartRequired, other.RestartRequired)
            && DscEquality.JsonDictionaryEquals(CopyLoops, other.CopyLoops)
            && SecurityContext == other.SecurityContext
            && string.Equals(Version, other.Version, StringComparison.Ordinal)
            && DscEquality.NullableJsonElementEquals(WhatIf, other.WhatIf);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Duration, StringComparer.Ordinal);
        hash.Add(StartDatetime);
        hash.Add(EndDatetime);
        hash.Add(ExecutionType);
        hash.Add(Operation);
        hash.Add(DscEquality.GetSequenceHashCode(RestartRequired));
        hash.Add(DscEquality.GetJsonDictionaryHashCode(CopyLoops));
        hash.Add(SecurityContext);
        hash.Add(Version, StringComparer.Ordinal);
        hash.Add(DscEquality.GetNullableJsonElementHashCode(WhatIf));
        return hash.ToHashCode();
    }
}