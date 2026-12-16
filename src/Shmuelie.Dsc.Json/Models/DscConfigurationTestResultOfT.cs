namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config test</c> with strongly-typed document metadata.
/// </summary>
/// <typeparam name="TDocumentMetadata">The custom operation-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationTestResult<TDocumentMetadata>
    : DscConfigurationResult<DscTestResponse, TDocumentMetadata>
    where TDocumentMetadata : DscMetadata;