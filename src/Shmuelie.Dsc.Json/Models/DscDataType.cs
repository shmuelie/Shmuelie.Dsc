using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Json;

/// <summary>
/// Identifies the data type of a DSC configuration parameter, function member, or output.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DscDataType>))]
public enum DscDataType
{
    /// <summary>
    /// String type (<c>string</c>).
    /// </summary>
    [JsonStringEnumMemberName("string")]
    String,

    /// <summary>
    /// Secure string type (<c>secureString</c>).
    /// </summary>
    [JsonStringEnumMemberName("secureString")]
    SecureString,

    /// <summary>
    /// Integer type (<c>int</c>).
    /// </summary>
    [JsonStringEnumMemberName("int")]
    Int,

    /// <summary>
    /// Boolean type (<c>bool</c>).
    /// </summary>
    [JsonStringEnumMemberName("bool")]
    Bool,

    /// <summary>
    /// Object type (<c>object</c>).
    /// </summary>
    [JsonStringEnumMemberName("object")]
    Object,

    /// <summary>
    /// Secure object type (<c>secureObject</c>).
    /// </summary>
    [JsonStringEnumMemberName("secureObject")]
    SecureObject,

    /// <summary>
    /// Array type (<c>array</c>).
    /// </summary>
    [JsonStringEnumMemberName("array")]
    Array
}