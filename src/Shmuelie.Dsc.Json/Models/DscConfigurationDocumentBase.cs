using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record for DSC configuration documents matching the DSC configuration JSON schema.
/// </summary>
public abstract record DscConfigurationDocumentBase
{
    private protected DscConfigurationDocumentBase()
    {
    }

    /// <summary>
    /// Gets the JSON schema URI declared by <c>$schema</c>.
    /// </summary>
    [JsonPropertyName("$schema")]
    public required string Schema { get; init; }

    /// <summary>
    /// Gets the optional configuration content version string, or <see langword="null"/> when omitted or null.
    /// </summary>
    [JsonPropertyName("contentVersion")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContentVersion { get; init; }

    /// <summary>
    /// Gets the configuration-level execution directives, if present.
    /// </summary>
    [JsonPropertyName("directives")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscConfigurationDirectives? Directives { get; init; }

    /// <summary>
    /// Gets top-level execution information emitted by DSC, if present.
    /// </summary>
    [JsonPropertyName("executionInformation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscExecutionInformation? ExecutionInformation { get; init; }

    /// <summary>
    /// Gets the declared configuration parameters keyed by parameter name, if present.
    /// </summary>
    [JsonPropertyName("parameters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, DscParameter>? Parameters { get; init; }

    /// <summary>
    /// Gets the declared configuration variables keyed by variable name, if present.
    /// </summary>
    [JsonPropertyName("variables")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>
    /// Gets the user-defined function namespaces declared in the configuration, if present.
    /// </summary>
    [JsonPropertyName("functions")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscUserFunction>? Functions { get; init; }

    /// <summary>
    /// Gets the declared configuration outputs keyed by output name, if present.
    /// </summary>
    [JsonPropertyName("outputs")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, DscOutput>? Outputs { get; init; }

    /// <summary>
    /// Gets the top-level resources as base resource nodes for internal traversal.
    /// </summary>
    internal abstract IReadOnlyList<DscConfigurationResourceBase> GetResources();

    /// <inheritdoc/>
    public virtual bool Equals(DscConfigurationDocumentBase? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || EqualityContract != other.EqualityContract)
        {
            return false;
        }

        return string.Equals(Schema, other.Schema, StringComparison.Ordinal)
            && string.Equals(ContentVersion, other.ContentVersion, StringComparison.Ordinal)
            && EqualityComparer<DscConfigurationDirectives?>.Default.Equals(Directives, other.Directives)
            && EqualityComparer<DscExecutionInformation?>.Default.Equals(ExecutionInformation, other.ExecutionInformation)
            && DscEquality.DictionaryEquals(Parameters, other.Parameters)
            && DscEquality.JsonDictionaryEquals(Variables, other.Variables)
            && DscEquality.SequenceEquals(Functions, other.Functions)
            && DscEquality.DictionaryEquals(Outputs, other.Outputs);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(EqualityContract);
        hash.Add(Schema, StringComparer.Ordinal);
        hash.Add(ContentVersion, StringComparer.Ordinal);
        hash.Add(Directives);
        hash.Add(ExecutionInformation);
        hash.Add(DscEquality.GetDictionaryHashCode(Parameters));
        hash.Add(DscEquality.GetJsonDictionaryHashCode(Variables));
        hash.Add(DscEquality.GetSequenceHashCode(Functions));
        hash.Add(DscEquality.GetDictionaryHashCode(Outputs));
        return hash.ToHashCode();
    }
}