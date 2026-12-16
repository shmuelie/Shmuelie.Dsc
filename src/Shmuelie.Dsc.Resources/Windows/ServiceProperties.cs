using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents the properties of a <c>Microsoft.Windows/Service</c> resource instance.
/// </summary>
public sealed record ServiceProperties
{
    /// <summary>
    /// Gets the short SCM service key name, if specified.
    /// </summary>
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; init; }

    /// <summary>
    /// Gets the friendly service display name, if specified.
    /// </summary>
    [JsonPropertyName("displayName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DisplayName { get; init; }

    /// <summary>
    /// Gets the human-readable service description, if specified.
    /// </summary>
    [JsonPropertyName("description")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; init; }

    /// <summary>
    /// Gets a read-only value indicating whether the service exists in the SCM.
    /// </summary>
    [JsonPropertyName("_exist")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Exist { get; init; }

    /// <summary>
    /// Gets the current or desired runtime status of the service.
    /// </summary>
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ServiceStatus? Status { get; init; }

    /// <summary>
    /// Gets the service start type.
    /// </summary>
    [JsonPropertyName("startType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ServiceStartType? StartType { get; init; }

    /// <summary>
    /// Gets the fully qualified path and arguments of the service binary.
    /// </summary>
    [JsonPropertyName("executablePath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExecutablePath { get; init; }

    /// <summary>
    /// Gets the logon account under which the service runs.
    /// </summary>
    [JsonPropertyName("logonAccount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LogonAccount { get; init; }

    /// <summary>
    /// Gets the boot error-control level of the service.
    /// </summary>
    [JsonPropertyName("errorControl")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ServiceErrorControl? ErrorControl { get; init; }

    /// <summary>
    /// Gets the list of service names this service depends on.
    /// </summary>
    [JsonPropertyName("dependencies")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Dependencies { get; init; }

    /// <inheritdoc/>
    public bool Equals(ServiceProperties? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null)
        {
            return false;
        }

        return string.Equals(Name, other.Name, StringComparison.Ordinal)
            && string.Equals(DisplayName, other.DisplayName, StringComparison.Ordinal)
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && Exist == other.Exist
            && Status == other.Status
            && StartType == other.StartType
            && string.Equals(ExecutablePath, other.ExecutablePath, StringComparison.Ordinal)
            && string.Equals(LogonAccount, other.LogonAccount, StringComparison.Ordinal)
            && ErrorControl == other.ErrorControl
            && DscEquality.SequenceEquals(Dependencies, other.Dependencies);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(DisplayName, StringComparer.Ordinal);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(Exist);
        hash.Add(Status);
        hash.Add(StartType);
        hash.Add(ExecutablePath, StringComparer.Ordinal);
        hash.Add(LogonAccount, StringComparer.Ordinal);
        hash.Add(ErrorControl);
        hash.Add(DscEquality.GetSequenceHashCode(Dependencies));
        return hash.ToHashCode();
    }
}