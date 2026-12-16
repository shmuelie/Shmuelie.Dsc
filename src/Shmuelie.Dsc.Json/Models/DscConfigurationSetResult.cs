namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config set</c>.
/// </summary>
public sealed record DscConfigurationSetResult : DscConfigurationResult<DscSetResponse>;