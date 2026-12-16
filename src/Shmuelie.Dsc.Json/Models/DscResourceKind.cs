using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the kind of a DSC v3 resource declared in a resource manifest.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscResourceKind>))]
public enum DscResourceKind
{
    /// <summary>
    /// A standard DSC resource.
    /// </summary>
    [JsonStringEnumMemberName("resource")]
    Resource,

    /// <summary>
    /// An adapter resource that invokes adapted resources.
    /// </summary>
    [JsonStringEnumMemberName("adapter")]
    Adapter,

    /// <summary>
    /// A group resource that processes nested resources.
    /// </summary>
    [JsonStringEnumMemberName("group")]
    Group,

    /// <summary>
    /// An importer resource that resolves external configuration documents.
    /// </summary>
    [JsonStringEnumMemberName("importer")]
    Importer,

    /// <summary>
    /// An exporter resource that exports resource instances.
    /// </summary>
    [JsonStringEnumMemberName("exporter")]
    Exporter,

    /// <summary>
    /// A configuration resource.
    /// </summary>
    [JsonStringEnumMemberName("configResource")]
    ConfigResource
}