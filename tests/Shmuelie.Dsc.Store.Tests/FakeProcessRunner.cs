using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Tools.Store;

namespace Shmuelie.Dsc.Store.Tests;

internal sealed class FakeStorePlatform(bool isWindows = true) : IStorePlatform
{
    public bool IsWindows { get; } = isWindows;
}

internal sealed class FakeProcessRunner : IDscToolProcessRunner
{
    private readonly Dictionary<string, string?> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<Func<string, IReadOnlyList<string>, DscToolProcessResult>> _handlers = new();

    public List<(string Executable, string[] Arguments)> Invocations { get; } = [];

    public int RefreshCount { get; private set; }

    public FakeProcessRunner WithCommand(string commandName, string? resolvedPath)
    {
        _commands[commandName] = resolvedPath;
        return this;
    }

    public FakeProcessRunner EnqueueResult(int exitCode, string stdout = "", string stderr = "", bool found = true)
    {
        _handlers.Enqueue((_, _) => new DscToolProcessResult(exitCode, stdout, stderr, found));
        return this;
    }

    public void RefreshProcessPath()
    {
        RefreshCount++;
    }

    public string? ResolveExecutable(string executableName)
    {
        return _commands.TryGetValue(executableName, out string? path) ? path : null;
    }

    public Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        Invocations.Add((executablePath, [.. arguments]));
        if (_handlers.Count == 0)
        {
            throw new InvalidOperationException(
                $"Unexpected process invocation: {executablePath} {string.Join(' ', arguments)}");
        }

        return Task.FromResult(_handlers.Dequeue()(executablePath, arguments));
    }
}