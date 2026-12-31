using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Python;

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Python/UvTool</c> resource instance.
/// </summary>
public sealed record UvToolResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for <c>uv</c> Python tools.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Python/UvTool";

    /// <summary>Initializes a new instance of the <see cref="UvToolResource"/> record.</summary>
    [SetsRequiredMembers]
    public UvToolResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the <c>uv</c> tool properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UvToolProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Python/PythonRuntime</c> resource instance.
/// </summary>
public sealed record PythonRuntimeResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for managed Python runtimes.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Python/PythonRuntime";

    /// <summary>Initializes a new instance of the <see cref="PythonRuntimeResource"/> record.</summary>
    [SetsRequiredMembers]
    public PythonRuntimeResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the Python runtime properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PythonRuntimeProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePythonResourcesJsonSerializerContext.Default.PythonRuntimeProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Python/PipPackage</c> resource instance.
/// </summary>
public sealed record PipPackageResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for Python pip packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Python/PipPackage";

    /// <summary>Initializes a new instance of the <see cref="PipPackageResource"/> record.</summary>
    [SetsRequiredMembers]
    public PipPackageResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the pip package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PipPackageProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Python/PipPackageList</c> resource instance.
/// </summary>
public sealed record PipPackageListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched pip packages.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Python/PipPackageList";

    /// <summary>Initializes a new instance of the <see cref="PipPackageListResource"/> record.</summary>
    [SetsRequiredMembers]
    public PipPackageListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched pip package properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PipPackageListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePythonResourcesJsonSerializerContext.Default.PipPackageListProperties);
    }
}

/// <summary>
/// Represents a <c>Shmuelie.Dsc.Python/UvToolList</c> resource instance.
/// </summary>
public sealed record UvToolListResource : DscConfigurationResourceBase
{
    /// <summary>The canonical DSC resource type identifier for batched <c>uv</c> CLI tools.</summary>
    public const string ResourceType = "Shmuelie.Dsc.Python/UvToolList";

    /// <summary>Initializes a new instance of the <see cref="UvToolListResource"/> record.</summary>
    [SetsRequiredMembers]
    public UvToolListResource()
    {
        Type = ResourceType;
    }

    /// <summary>Gets the batched <c>uv</c> tool properties, if present.</summary>
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UvToolListProperties? Properties { get; init; }

    /// <summary>Gets the metadata object attached to this resource, if present.</summary>
    [JsonPropertyName("metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DscMetadata? Metadata { get; init; }

    /// <inheritdoc/>
    protected override JsonElement? GetProperties()
    {
        return Properties is null
            ? null
            : JsonSerializer.SerializeToElement(Properties, ShmueliePythonResourcesJsonSerializerContext.Default.UvToolListProperties);
    }
}
