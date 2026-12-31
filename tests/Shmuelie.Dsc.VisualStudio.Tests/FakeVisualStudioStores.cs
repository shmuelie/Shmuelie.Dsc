using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.VisualStudio;

namespace Shmuelie.Dsc.VisualStudio.Tests;

internal sealed class FakeVisualStudioPlatform(bool isWindows) : IVisualStudioPlatform
{
    public bool IsWindows => isWindows;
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