using System.Collections.Concurrent;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.DotNet.Tests;

internal sealed class FakeProcessRunner : IDscToolProcessRunner
{
    private readonly Dictionary<string, string> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<Func<string, IReadOnlyList<string>, DscToolProcessResult>> _handlers = new();

    public ConcurrentQueue<(string Executable, IReadOnlyList<string> Arguments)> Invocations { get; } = new();

    public FakeProcessRunner WithCommand(string name, string resolvedPath)
    {
        _commands[name] = resolvedPath;
        return this;
    }

    public FakeProcessRunner EnqueueResult(int exitCode, string stdout = "", string stderr = "", bool found = true)
    {
        _handlers.Enqueue((_, _) => new DscToolProcessResult(exitCode, stdout, stderr, found));
        return this;
    }

    public string? ResolveExecutable(string commandName) =>
        _commands.TryGetValue(commandName, out string? resolved) ? resolved : null;

    public void RefreshProcessPath()
    {
    }

    public Task<DscToolProcessResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        Invocations.Enqueue((executable, [.. arguments]));
        if (_handlers.TryDequeue(out Func<string, IReadOnlyList<string>, DscToolProcessResult>? handler))
        {
            return Task.FromResult(handler(executable, arguments));
        }

        return Task.FromResult(new DscToolProcessResult(0, string.Empty, string.Empty, true));
    }
}