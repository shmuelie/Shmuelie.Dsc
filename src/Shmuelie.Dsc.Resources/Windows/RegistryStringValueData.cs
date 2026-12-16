namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_SZ</c> string registry value.
/// </summary>
/// <param name="Value">The registry string value.</param>
public sealed record RegistryStringValueData(string Value) : RegistryValueData;