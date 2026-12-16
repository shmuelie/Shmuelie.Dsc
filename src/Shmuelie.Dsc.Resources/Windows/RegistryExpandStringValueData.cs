namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents a <c>REG_EXPAND_SZ</c> expandable string registry value.
/// </summary>
/// <param name="Value">The expandable registry string value.</param>
public sealed record RegistryExpandStringValueData(string Value) : RegistryValueData;