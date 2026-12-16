using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents a DSC v3 resource manifest (<c>*.dsc.resource.json</c> / <c>*.dsc.resource.yaml</c>).
/// </summary>
public sealed record DscResourceManifest
{
    /// <summary>
    /// Gets the canonical URI of the DSC resource manifest JSON Schema.
    /// </summary>
    [JsonPropertyName("$schema")]
    public required string Schema { get; init; }

    /// <summary>
    /// Gets the fully qualified DSC resource type name (for example <c>Microsoft.Windows/Registry</c>).
    /// </summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>
    /// Gets the semantic version of the DSC resource.
    /// </summary>
    [JsonPropertyName("version")]
    public required string Version { get; init; }

    /// <summary>
    /// Gets an optional short synopsis of the resource's purpose.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets the optional resource kind.
    /// </summary>
    [JsonPropertyName("kind")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceKind? Kind { get; init; }

    /// <summary>
    /// Gets an optional condition expression controlling whether the resource is active.
    /// </summary>
    [JsonPropertyName("condition")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Condition { get; init; }

    /// <summary>
    /// Gets an optional deprecation notice displayed when the resource is used.
    /// </summary>
    [JsonPropertyName("deprecationMessage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeprecationMessage { get; init; }

    /// <summary>
    /// Gets optional searchable tags for the resource.
    /// </summary>
    [JsonPropertyName("tags")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>
    /// Gets the optional persistent JSON-RPC server transport configuration.
    /// </summary>
    [JsonPropertyName("jsonrpc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceJsonRpc? JsonRpc { get; init; }

    /// <summary>
    /// Gets the optional <c>get</c> operation definition.
    /// </summary>
    [JsonPropertyName("get")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceGetMethod? Get { get; init; }

    /// <summary>
    /// Gets the optional <c>set</c> operation definition.
    /// </summary>
    [JsonPropertyName("set")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceSetMethod? Set { get; init; }

    /// <summary>
    /// Gets the optional <c>whatIf</c> operation definition.
    /// </summary>
    [JsonPropertyName("whatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceSetMethod? WhatIf { get; init; }

    /// <summary>
    /// Gets the optional <c>test</c> operation definition.
    /// </summary>
    [JsonPropertyName("test")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceTestMethod? Test { get; init; }

    /// <summary>
    /// Gets the optional <c>delete</c> operation definition.
    /// </summary>
    [JsonPropertyName("delete")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceDeleteMethod? Delete { get; init; }

    /// <summary>
    /// Gets the optional <c>export</c> operation definition.
    /// </summary>
    [JsonPropertyName("export")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceExportMethod? Export { get; init; }

    /// <summary>
    /// Gets the optional <c>resolve</c> operation definition.
    /// </summary>
    [JsonPropertyName("resolve")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceResolveMethod? Resolve { get; init; }

    /// <summary>
    /// Gets the optional <c>validate</c> operation definition.
    /// </summary>
    [JsonPropertyName("validate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceValidateMethod? Validate { get; init; }

    /// <summary>
    /// Gets the optional adapter definition when the resource is an adapter.
    /// </summary>
    [JsonPropertyName("adapter")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceAdapter? Adapter { get; init; }

    /// <summary>
    /// Gets the optional map of integer exit codes (as strings) to human-readable descriptions.
    /// </summary>
    [JsonPropertyName("exitCodes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? ExitCodes { get; init; }

    /// <summary>
    /// Gets the optional resource instance JSON Schema declaration (command or embedded).
    /// </summary>
    [JsonPropertyName("schema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceSchema? ResourceSchema { get; init; }

    /// <summary>
    /// Gets optional custom metadata attached to the manifest.
    /// </summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties preserved across round-trips.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceManifest? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Schema, other.Schema, StringComparison.Ordinal)
            && string.Equals(Type, other.Type, StringComparison.Ordinal)
            && string.Equals(Version, other.Version, StringComparison.Ordinal)
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && Kind == other.Kind
            && string.Equals(Condition, other.Condition, StringComparison.Ordinal)
            && string.Equals(DeprecationMessage, other.DeprecationMessage, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Tags, other.Tags)
            && EqualityComparer<DscResourceJsonRpc?>.Default.Equals(JsonRpc, other.JsonRpc)
            && EqualityComparer<DscResourceGetMethod?>.Default.Equals(Get, other.Get)
            && EqualityComparer<DscResourceSetMethod?>.Default.Equals(Set, other.Set)
            && EqualityComparer<DscResourceSetMethod?>.Default.Equals(WhatIf, other.WhatIf)
            && EqualityComparer<DscResourceTestMethod?>.Default.Equals(Test, other.Test)
            && EqualityComparer<DscResourceDeleteMethod?>.Default.Equals(Delete, other.Delete)
            && EqualityComparer<DscResourceExportMethod?>.Default.Equals(Export, other.Export)
            && EqualityComparer<DscResourceResolveMethod?>.Default.Equals(Resolve, other.Resolve)
            && EqualityComparer<DscResourceValidateMethod?>.Default.Equals(Validate, other.Validate)
            && EqualityComparer<DscResourceAdapter?>.Default.Equals(Adapter, other.Adapter)
            && DscEquality.DictionaryEquals(ExitCodes, other.ExitCodes)
            && EqualityComparer<DscResourceSchema?>.Default.Equals(ResourceSchema, other.ResourceSchema)
            && EqualityComparer<DscMetadata?>.Default.Equals(Metadata, other.Metadata)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Schema, StringComparer.Ordinal);
        hash.Add(Type, StringComparer.Ordinal);
        hash.Add(Version, StringComparer.Ordinal);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(Kind);
        hash.Add(Condition, StringComparer.Ordinal);
        hash.Add(DeprecationMessage, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Tags));
        hash.Add(JsonRpc);
        hash.Add(Get);
        hash.Add(Set);
        hash.Add(WhatIf);
        hash.Add(Test);
        hash.Add(Delete);
        hash.Add(Export);
        hash.Add(Resolve);
        hash.Add(Validate);
        hash.Add(Adapter);
        hash.Add(DscEquality.GetDictionaryHashCode(ExitCodes));
        hash.Add(ResourceSchema);
        hash.Add(Metadata);
        hash.Add(DscEquality.GetJsonDictionaryHashCode(ExtensionData));
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents a multi-resource DSC manifest list (<c>*.dsc.manifests.json</c>).
/// </summary>
public sealed record DscResourceManifestList
{
    /// <summary>
    /// Gets the resource manifests contained in the list.
    /// </summary>
    [JsonPropertyName("resources")]
    public required IReadOnlyList<DscResourceManifest> Resources { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceManifestList? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && DscEquality.SequenceEquals(Resources, other.Resources)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            DscEquality.GetSequenceHashCode(Resources),
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}