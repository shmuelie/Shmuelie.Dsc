namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config get</c> with strongly-typed document and resource metadata.
/// </summary>
/// <typeparam name="TDocumentMetadata">The custom operation-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationGetResult<TDocumentMetadata, TResourceMetadata>
    : DscConfigurationResult<DscGetResponse, TDocumentMetadata, TResourceMetadata>
    where TDocumentMetadata : DscMetadata
    where TResourceMetadata : DscMetadata;