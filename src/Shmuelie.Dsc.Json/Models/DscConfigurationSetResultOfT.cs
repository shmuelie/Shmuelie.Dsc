namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config set</c> with strongly-typed document metadata.
/// </summary>
/// <typeparam name="TDocumentMetadata">The custom operation-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
public sealed record DscConfigurationSetResult<TDocumentMetadata>
    : DscConfigurationResult<DscSetResponse, TDocumentMetadata>
    where TDocumentMetadata : DscMetadata;