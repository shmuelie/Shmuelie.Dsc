namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config test</c> with strongly-typed document and resource metadata.
/// </summary>
/// <typeparam name="TDocumentMetadata">The custom operation-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationTestResult<TDocumentMetadata, TResourceMetadata>
    : DscConfigurationResult<DscTestResponse, TDocumentMetadata, TResourceMetadata>
    where TDocumentMetadata : DscMetadata
    where TResourceMetadata : DscMetadata;