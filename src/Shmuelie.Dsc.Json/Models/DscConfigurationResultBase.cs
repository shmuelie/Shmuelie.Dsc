using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record for DSC configuration operation result envelopes (<c>get</c>, <c>test</c>, and <c>set</c>).
/// </summary>
public abstract record DscConfigurationResultBase
{
    private protected DscConfigurationResultBase()
    {
    }

    /// <summary>
    /// Gets top-level execution information emitted by DSC, if present.
    /// </summary>
    [JsonPropertyName("executionInformation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionInformation? ExecutionInformation { get; init; }

    /// <summary>
    /// Gets the structured diagnostic messages emitted by resources during the operation.
    /// </summary>
    [JsonPropertyName("messages")]
    public required IReadOnlyList<DscResourceMessage> Messages { get; init; }

    /// <summary>
    /// Gets a value indicating whether any validation or resource execution error occurred.
    /// </summary>
    [JsonPropertyName("hadErrors")]
    public required bool HadErrors { get; init; }

    /// <summary>
    /// Gets the operation outputs keyed by output name, if present.
    /// </summary>
    [JsonPropertyName("outputs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? Outputs { get; init; }

    /// <inheritdoc/>
    public virtual bool Equals(DscConfigurationResultBase? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract)
        {
            return false;
        }

        return EqualityComparer<DscExecutionInformation?>.Default.Equals(ExecutionInformation, other.ExecutionInformation)
            && DscEquality.SequenceEquals(Messages, other.Messages)
            && HadErrors == other.HadErrors
            && DscEquality.JsonDictionaryEquals(Outputs, other.Outputs);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            EqualityContract,
            ExecutionInformation,
            DscEquality.GetSequenceHashCode(Messages),
            HadErrors,
            DscEquality.GetJsonDictionaryHashCode(Outputs));
    }
}