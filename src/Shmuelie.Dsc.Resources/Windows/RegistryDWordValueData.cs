namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_DWORD</c> unsigned 32-bit integer registry value.
/// </summary>
/// <param name="Value">The 32-bit unsigned integer value.</param>
public sealed record RegistryDWordValueData(uint Value) : RegistryValueData;