using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Discriminated union representing a typed Windows Registry <c>valueData</c> payload.
/// </summary>
[JsonConverter(typeof(RegistryValueDataJsonConverter))]
public abstract record RegistryValueData
{
    private protected RegistryValueData()
    {
    }
}