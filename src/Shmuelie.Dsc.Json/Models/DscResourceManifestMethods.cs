using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the <c>jsonrpc</c> persistent transport configuration in a DSC v3 resource manifest.
/// </summary>
public sealed record DscResourceJsonRpc
{
    /// <summary>
    /// Gets the executable invoked to host the persistent JSON-RPC server.
    /// </summary>
    [JsonPropertyName("executable")]
    public required string Executable { get; init; }

    /// <summary>
    /// Gets optional command-line arguments passed when starting the JSON-RPC server.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Args { get; init; }

    /// <summary>
    /// Gets the optional initialization timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("initializeTimeoutMS")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ulong? InitializeTimeoutMs { get; init; }

    /// <summary>
    /// Gets the optional per-request timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("requestTimeoutMS")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ulong? RequestTimeoutMs { get; init; }

    /// <summary>
    /// Gets the optional shutdown timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("shutdownTimeoutMS")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ulong? ShutdownTimeoutMs { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceJsonRpc? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && InitializeTimeoutMs == other.InitializeTimeoutMs
            && RequestTimeoutMs == other.RequestTimeoutMs
            && ShutdownTimeoutMs == other.ShutdownTimeoutMs
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Executable, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Args));
        hash.Add(InitializeTimeoutMs);
        hash.Add(RequestTimeoutMs);
        hash.Add(ShutdownTimeoutMs);
        hash.Add(DscEquality.GetJsonDictionaryHashCode(ExtensionData));
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the <c>get</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceGetMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets the required security context for this operation, if specified.
    /// </summary>
    [JsonPropertyName("requireSecurityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? RequireSecurityContext { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceGetMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && RequireSecurityContext == other.RequireSecurityContext
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            Input,
            RequireSecurityContext,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents a <c>set</c> or <c>whatIf</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceSetMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource performs its own pretest before applying changes.
    /// </summary>
    [JsonPropertyName("implementsPretest")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ImplementsPretest { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource handles <c>_exist</c> directly in <c>set</c>.
    /// </summary>
    [JsonPropertyName("handlesExist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HandlesExist { get; init; }

    /// <summary>
    /// Gets the expected return format from the <c>set</c> command.
    /// </summary>
    [JsonPropertyName("return")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscReturnKind? Return { get; init; }

    /// <summary>
    /// Gets the expected return format when running in what-if mode.
    /// </summary>
    [JsonPropertyName("whatIfReturns")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscReturnKind? WhatIfReturns { get; init; }

    /// <summary>
    /// Gets a value indicating whether JSON-RPC <c>set</c> supports native what-if execution.
    /// </summary>
    [JsonPropertyName("supportsWhatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SupportsWhatIf { get; init; }

    /// <summary>
    /// Gets the required security context for this operation, if specified.
    /// </summary>
    [JsonPropertyName("requireSecurityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? RequireSecurityContext { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceSetMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && ImplementsPretest == other.ImplementsPretest
            && HandlesExist == other.HandlesExist
            && Return == other.Return
            && WhatIfReturns == other.WhatIfReturns
            && SupportsWhatIf == other.SupportsWhatIf
            && RequireSecurityContext == other.RequireSecurityContext
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Executable, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Args));
        hash.Add(Input);
        hash.Add(ImplementsPretest);
        hash.Add(HandlesExist);
        hash.Add(Return);
        hash.Add(WhatIfReturns);
        hash.Add(SupportsWhatIf);
        hash.Add(RequireSecurityContext);
        hash.Add(DscEquality.GetJsonDictionaryHashCode(ExtensionData));
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the <c>test</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceTestMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets the expected return format from the <c>test</c> command.
    /// </summary>
    [JsonPropertyName("return")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscReturnKind? Return { get; init; }

    /// <summary>
    /// Gets the required security context for this operation, if specified.
    /// </summary>
    [JsonPropertyName("requireSecurityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? RequireSecurityContext { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceTestMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && Return == other.Return
            && RequireSecurityContext == other.RequireSecurityContext
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            Input,
            Return,
            RequireSecurityContext,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>delete</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceDeleteMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets a value indicating whether JSON-RPC <c>delete</c> supports native what-if execution.
    /// </summary>
    [JsonPropertyName("supportsWhatIf")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SupportsWhatIf { get; init; }

    /// <summary>
    /// Gets the required security context for this operation, if specified.
    /// </summary>
    [JsonPropertyName("requireSecurityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? RequireSecurityContext { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceDeleteMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && SupportsWhatIf == other.SupportsWhatIf
            && RequireSecurityContext == other.RequireSecurityContext
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            Input,
            SupportsWhatIf,
            RequireSecurityContext,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>export</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceExportMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets the required security context for this operation, if specified.
    /// </summary>
    [JsonPropertyName("requireSecurityContext")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscSecurityContextKind? RequireSecurityContext { get; init; }

    /// <summary>
    /// Gets the optional export filter schema declaration.
    /// </summary>
    [JsonPropertyName("schema")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceSchema? Schema { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resource supports filtering during export.
    /// </summary>
    [JsonPropertyName("supportsFiltering")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SupportsFiltering { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceExportMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && RequireSecurityContext == other.RequireSecurityContext
            && EqualityComparer<DscResourceSchema?>.Default.Equals(Schema, other.Schema)
            && SupportsFiltering == other.SupportsFiltering
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Executable, StringComparer.Ordinal);
        hash.Add(DscEquality.GetSequenceHashCode(Args));
        hash.Add(Input);
        hash.Add(RequireSecurityContext);
        hash.Add(Schema);
        hash.Add(SupportsFiltering);
        hash.Add(DscEquality.GetJsonDictionaryHashCode(ExtensionData));
        return hash.ToHashCode();
    }
}

/// <summary>
/// Represents the <c>resolve</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceResolveMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceResolveMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            Input,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>validate</c> operation definition in a DSC resource manifest.
/// </summary>
public sealed record DscResourceValidateMethod
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets how DSC passes input to the method, if specified.
    /// </summary>
    [JsonPropertyName("input")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscInputKind? Input { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceValidateMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && Input == other.Input
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            Input,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>list</c> command inside an adapter resource manifest definition.
/// </summary>
public sealed record DscResourceListMethod
{
    /// <summary>
    /// Gets the command executable.
    /// </summary>
    [JsonPropertyName("executable")]
    public required string Executable { get; init; }

    /// <summary>
    /// Gets optional literal command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Args { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceListMethod? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>adapter</c> section of an adapter DSC resource manifest.
/// </summary>
public sealed record DscResourceAdapter
{
    /// <summary>
    /// Gets the command used to list adapted resources, if specified.
    /// </summary>
    [JsonPropertyName("list")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceListMethod? List { get; init; }

    /// <summary>
    /// Gets how the adapter accepts configuration input from DSC.
    /// </summary>
    [JsonPropertyName("inputKind")]
    public required DscAdapterInputKind InputKind { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceAdapter? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && EqualityComparer<DscResourceListMethod?>.Default.Equals(List, other.List)
            && InputKind == other.InputKind
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            List,
            InputKind,
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the command used to obtain a resource's JSON Schema dynamically.
/// </summary>
public sealed record DscResourceSchemaCommand
{
    /// <summary>
    /// Gets the command executable (optional when the manifest uses <c>jsonrpc</c>).
    /// </summary>
    [JsonPropertyName("executable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Executable { get; init; }

    /// <summary>
    /// Gets the optional command arguments.
    /// </summary>
    [JsonPropertyName("args")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DscCommandArgument>? Args { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceSchemaCommand? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Args, other.Args)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Args),
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}

/// <summary>
/// Represents the <c>schema</c> section of a DSC resource manifest (either command-generated or embedded).
/// </summary>
public sealed record DscResourceSchema
{
    /// <summary>
    /// Gets the command definition that outputs the resource's JSON Schema, if command-based.
    /// </summary>
    [JsonPropertyName("command")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscResourceSchemaCommand? Command { get; init; }

    /// <summary>
    /// Gets the embedded JSON Schema document, if embedded directly in the manifest.
    /// </summary>
    [JsonPropertyName("embedded")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Embedded { get; init; }

    /// <summary>
    /// Gets or sets forward-compatible extension properties.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <inheritdoc/>
    public bool Equals(DscResourceSchema? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null
            && EqualityComparer<DscResourceSchemaCommand?>.Default.Equals(Command, other.Command)
            && DscEquality.NullableJsonElementEquals(Embedded, other.Embedded)
            && DscEquality.JsonDictionaryEquals(ExtensionData, other.ExtensionData);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Command,
            DscEquality.GetNullableJsonElementHashCode(Embedded),
            DscEquality.GetJsonDictionaryHashCode(ExtensionData));
    }
}