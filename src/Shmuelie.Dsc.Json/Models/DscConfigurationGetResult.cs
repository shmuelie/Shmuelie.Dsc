namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config get</c>.
/// </summary>
public sealed record DscConfigurationGetResult : DscConfigurationResult<DscGetResponse>;