using System.Text.Json.Serialization;

namespace Shmuelie.Dsc.Resources.WinGet;

/// <summary>
/// Identifies how <c>Microsoft.WinGet/Package</c> matches package identifiers and names.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WinGetMatchOption>))]
public enum WinGetMatchOption
{
    /// <summary>
    /// Exact case-sensitive match (<c>equals</c>).
    /// </summary>
    [JsonStringEnumMemberName("equals")]
    Equals,

    /// <summary>
    /// Exact case-insensitive match (<c>equalsCaseInsensitive</c>).
    /// </summary>
    [JsonStringEnumMemberName("equalsCaseInsensitive")]
    EqualsCaseInsensitive,

    /// <summary>
    /// Case-insensitive prefix match (<c>startsWithCaseInsensitive</c>).
    /// </summary>
    [JsonStringEnumMemberName("startsWithCaseInsensitive")]
    StartsWithCaseInsensitive,

    /// <summary>
    /// Case-insensitive substring match (<c>containsCaseInsensitive</c>).
    /// </summary>
    [JsonStringEnumMemberName("containsCaseInsensitive")]
    ContainsCaseInsensitive
}