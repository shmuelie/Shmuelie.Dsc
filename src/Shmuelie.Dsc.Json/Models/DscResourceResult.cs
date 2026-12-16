using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a single resource entry within a DSC operation result, carrying either a leaf response or child results.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
public sealed record DscResourceResult<TResponse>
    where TResponse : DscResponse
{
    /// <summary>
    /// Gets top-level execution information emitted for this resource, if present.
    /// </summary>
    [JsonPropertyName("executionInformation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionInformation? ExecutionInformation { get; init; }

    /// <summary>
    /// Gets the metadata object attached to this resource result, if present.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets the resource instance name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// Gets the fully qualified DSC resource type name.
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>
    /// Gets either a <see cref="DscLeafResult{TResponse}"/> or a <see cref="DscChildResults{TResponse}"/> payload.
    /// </summary>
    [JsonPropertyName("result")]
    public required DscResult<TResponse> Result { get; init; }
}