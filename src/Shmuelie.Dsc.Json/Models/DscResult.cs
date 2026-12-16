using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Discriminated union representing either a leaf resource response or a list of nested child resource results.
/// </summary>
/// <typeparam name="TResponse">The leaf response type corresponding to the DSC operation.</typeparam>
[JsonConverter(typeof(DscResultJsonConverterFactory))]
public abstract record DscResult<TResponse>
    where TResponse : DscResponse
{
    private protected DscResult()
    {
    }
}