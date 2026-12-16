namespace Shmuelie.Dsc.Json;

/// <summary>
/// Represents the envelope returned by <c>dsc config test</c>.
/// </summary>
public sealed record DscConfigurationTestResult : DscConfigurationResult<DscTestResponse>;