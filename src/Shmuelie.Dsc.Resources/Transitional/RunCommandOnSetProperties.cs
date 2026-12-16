using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Transitional;

/// <summary>
/// Represents the properties of a <c>Microsoft.DSC.Transitional/RunCommandOnSet</c> resource instance.
/// </summary>
public sealed record RunCommandOnSetProperties
{
    /// <summary>
    /// Gets the executable program or command to invoke during <c>set</c>.
    /// </summary>
    [JsonPropertyName("executable")]
    public required string Executable { get; init; }

    /// <summary>
    /// Gets the ordered command-line arguments passed to <see cref="Executable"/>, if specified.
    /// </summary>
    [JsonPropertyName("arguments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Arguments { get; init; }

    /// <summary>
    /// Gets the expected exit code indicating success, if specified.
    /// </summary>
    [JsonPropertyName("exitCode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExitCode { get; init; }

    /// <inheritdoc/>
    public bool Equals(RunCommandOnSetProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Executable, other.Executable, StringComparison.Ordinal)
            && DscEquality.SequenceEquals(Arguments, other.Arguments)
            && ExitCode == other.ExitCode;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Executable is null ? 0 : StringComparer.Ordinal.GetHashCode(Executable),
            DscEquality.GetSequenceHashCode(Arguments),
            ExitCode);
    }
}