namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_QWORD</c> unsigned 64-bit integer registry value.
/// </summary>
/// <param name="Value">The 64-bit unsigned integer value.</param>
public sealed record RegistryQWordValueData(ulong Value) : RegistryValueData;