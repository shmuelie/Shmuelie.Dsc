using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Base record representing an entry in a DSC resource manifest command <c>args</c> array.
/// </summary>
[JsonConverter(typeof(DscCommandArgumentJsonConverter))]
public abstract record DscCommandArgument
{
    private protected DscCommandArgument()
    {
    }
}

/// <summary>
/// Represents a literal string command argument.
/// </summary>
/// <param name="Value">The literal argument string.</param>
public sealed record DscStringCommandArgument(string Value) : DscCommandArgument;

/// <summary>
/// Represents a <c>jsonInputArg</c> command argument that passes serialized JSON input.
/// </summary>
public sealed record DscJsonInputCommandArgument : DscCommandArgument
{
    /// <summary>
    /// Gets the CLI flag or parameter name accepting the JSON input string.
    /// </summary>
    [JsonPropertyName("jsonInputArg")]
    public required string JsonInputArg { get; init; }

    /// <summary>
    /// Gets a value indicating whether the argument is mandatory even when input is omitted.
    /// </summary>
    [JsonPropertyName("mandatory")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Mandatory { get; init; }
}

/// <summary>
/// Represents an <c>adaptedContentArg</c> command argument for adapter resources.
/// </summary>
/// <param name="AdaptedContentArg">The CLI flag accepting adapted content JSON.</param>
public sealed record DscAdaptedContentCommandArgument(string AdaptedContentArg) : DscCommandArgument;

/// <summary>
/// Represents a <c>whatIfArg</c> command argument passed during what-if execution.
/// </summary>
/// <param name="WhatIfArg">The CLI flag passed when running in what-if mode.</param>
public sealed record DscWhatIfCommandArgument(string WhatIfArg) : DscCommandArgument;

/// <summary>
/// Represents a <c>resourcePathArg</c> command argument passing the resource file path.
/// </summary>
public sealed record DscResourcePathCommandArgument : DscCommandArgument
{
    /// <summary>
    /// Gets the CLI flag accepting the resource path.
    /// </summary>
    [JsonPropertyName("resourcePathArg")]
    public required string ResourcePathArg { get; init; }

    /// <summary>
    /// Gets a value indicating whether the path value should be wrapped in quotes.
    /// </summary>
    [JsonPropertyName("includeQuotes")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IncludeQuotes { get; init; }
}

/// <summary>
/// Represents a <c>resourceTypeArg</c> command argument passing the fully qualified resource type name.
/// </summary>
/// <param name="ResourceTypeArg">The CLI flag accepting the resource type name.</param>
public sealed record DscResourceTypeCommandArgument(string ResourceTypeArg) : DscCommandArgument;

/// <summary>
/// Represents a <c>resourceVersionArg</c> command argument passing the resource semantic version.
/// </summary>
/// <param name="ResourceVersionArg">The CLI flag accepting the resource version.</param>
public sealed record DscResourceVersionCommandArgument(string ResourceVersionArg) : DscCommandArgument;

/// <summary>
/// Preserves a forward-compatible unrecognized object argument from a DSC resource manifest.
/// </summary>
public sealed record DscCustomCommandArgument : DscCommandArgument
{
    /// <summary>
    /// Gets the raw JSON object representing the unrecognized command argument.
    /// </summary>
    public required JsonElement RawValue { get; init; }

    /// <inheritdoc/>
    public bool Equals(DscCustomCommandArgument? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return other is not null && DscEquality.JsonElementEquals(RawValue, other.RawValue);
    }

    /// <inheritdoc/>
    public override int GetHashCode() => DscEquality.GetJsonElementHashCode(RawValue);
}