namespace Shmuelie.Dsc.Resources.Windows;

/// <summary>
/// Represents an empty <c>REG_NONE</c> registry value (<c>"None"</c>).
/// </summary>
public sealed record RegistryNoneValueData : RegistryValueData
{
    /// <summary>
    /// Gets the singleton <see cref="RegistryNoneValueData"/> instance.
    /// </summary>
    public static RegistryNoneValueData Instance { get; } = new();
}