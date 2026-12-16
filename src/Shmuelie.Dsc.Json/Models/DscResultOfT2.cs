using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Discriminated union representing either a leaf resource response or a list of nested child resource results with typed resource metadata.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
/// <typeparam name="TResourceMetadata">The custom resource-result metadata POCO type derived from <see cref="DscMetadata"/>.</typeparam>
[JsonConverter(typeof(DscResultJsonConverterFactory))]
public abstract record DscResult<TResponse, TResourceMetadata>
    where TResponse : DscResponse
    where TResourceMetadata : DscMetadata
{
    private protected DscResult()
    {
    }
}