using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.Windows;

namespace Shmuelie.Dsc.Windows.Tests;

internal sealed class FakeWindowsPlatform(bool isWindows) : IWindowsPlatform
{
    public bool IsWindows => isWindows;
}

internal sealed class FakeRegistryStore : IWindowsRegistryStore
{
    public Dictionary<(string KeyPath, string ValueName), string> Values { get; } = [];

    public string? GetStringValue(string keyPath, string valueName)
    {
        return Values.TryGetValue((keyPath, valueName), out string? value) ? value : null;
    }

    public void SetStringValue(string keyPath, string valueName, string value)
    {
        Values[(keyPath, valueName)] = value;
    }
}

internal sealed class FakeLocalGroupStore : ILocalGroupStore
{
    public Dictionary<string, List<string>> Groups { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<(string GroupName, string[] Added)> AddCalls { get; } = [];

    public IReadOnlyList<string> GetMembers(string groupName)
    {
        return Groups.TryGetValue(groupName, out List<string>? members) ? [.. members] : [];
    }

    public void AddMembers(string groupName, IReadOnlyList<string> members)
    {
        AddCalls.Add((groupName, [.. members]));
        if (!Groups.TryGetValue(groupName, out List<string>? existing))
        {
            existing = [];
            Groups[groupName] = existing;
        }

        existing.AddRange(members);
    }
}

internal sealed class FakeWindowsPrincipalResolver : IWindowsPrincipalResolver
{
    public Dictionary<string, string> Sids { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? TryResolveToSid(string principal)
    {
        return Sids.TryGetValue(principal.Trim(), out string? sid) ? sid : null;
    }
}

internal sealed class FakeScheduledTaskStore : IScheduledTaskStore
{
    public Dictionary<string, ScheduledTaskInfo> Tasks { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<(string Name, string Xml)> RegisteredXml { get; } = [];

    public IWindowsPrincipalResolver? StoredPrincipalNormalizer { get; init; }

    public Task<ScheduledTaskInfo?> GetTaskAsync(string name, CancellationToken cancellationToken)
    {
        return Task.FromResult(Tasks.TryGetValue(name, out ScheduledTaskInfo? info) ? info : null);
    }

    public Task RegisterTaskXmlAsync(string name, string xmlContent, CancellationToken cancellationToken)
    {
        RegisteredXml.Add((name, xmlContent));
        ScheduledTaskInfo parsed = SchtasksScheduledTaskStore.ParseTaskXml(name, xmlContent);
        if (StoredPrincipalNormalizer is not null)
        {
            parsed = parsed with
            {
                UserId = string.IsNullOrWhiteSpace(parsed.UserId)
                    ? parsed.UserId
                    : StoredPrincipalNormalizer.TryResolveToSid(parsed.UserId) ?? parsed.UserId,
                GroupId = string.IsNullOrWhiteSpace(parsed.GroupId)
                    ? parsed.GroupId
                    : StoredPrincipalNormalizer.TryResolveToSid(parsed.GroupId) ?? parsed.GroupId,
            };
        }

        Tasks[name] = parsed;
        return Task.CompletedTask;
    }
}

internal sealed class FakeVsEnvironment(
    string? vsWherePath,
    bool devenvRunning,
    string localAppDataDir,
    string? vsInstallerPath = null,
    string? vsInstancesRootPath = null) : IVsEnvironment
{
    public string? ResolveVsWherePath() => vsWherePath;

    public string? ResolveVsInstallerPath() => vsInstallerPath;

    public string GetVsInstancesRootPath() => vsInstancesRootPath ?? Path.Combine(localAppDataDir, "_Instances");

    public bool IsDevenvRunning(string devenvPath) => devenvRunning;

    public string GetDefaultLocalAppDataDir() => localAppDataDir;
}

internal sealed class FakeProcessRunner : IDscToolProcessRunner
{
    private readonly Queue<Func<string, IReadOnlyList<string>, TimeSpan?, DscToolProcessResult>> _handlers = new();

    public List<(string Executable, string[] Arguments, TimeSpan? Timeout)> Invocations { get; } = [];

    public FakeProcessRunner EnqueueResult(int exitCode, string stdout = "", string stderr = "", bool found = true)
    {
        _handlers.Enqueue((_, _, _) => new DscToolProcessResult(exitCode, stdout, stderr, found));
        return this;
    }

    public FakeProcessRunner EnqueueHandler(Func<string, IReadOnlyList<string>, TimeSpan?, DscToolProcessResult> handler)
    {
        _handlers.Enqueue(handler);
        return this;
    }

    public void RefreshProcessPath()
    {
    }

    public string? ResolveExecutable(string executableName) => executableName;

    public Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        Invocations.Add((executablePath, [.. arguments], timeout));
        if (_handlers.Count == 0)
        {
            throw new InvalidOperationException($"Unexpected process call: {executablePath}");
        }

        return Task.FromResult(_handlers.Dequeue()(executablePath, arguments, timeout));
    }
}