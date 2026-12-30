using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.PowerShell.Tests;

internal sealed class FakeProcessRunner : IDscToolProcessRunner
{
    private readonly Dictionary<string, string?> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<Func<string, IReadOnlyList<string>, DscToolProcessResult>> _handlers = new();

    public List<(string Executable, string[] Arguments)> Invocations { get; } = [];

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

    public FakeProcessRunner EnqueueCallback(Func<string, IReadOnlyList<string>, DscToolProcessResult> callback)
    {
        _handlers.Enqueue(callback);
        return this;
    }

    public void RefreshProcessPath()
    {
    }

    public string? ResolveExecutable(string executableName) =>
        _commands.TryGetValue(executableName, out string? path) ? path : null;

    public Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        Invocations.Add((executablePath, [.. arguments]));
        if (_handlers.Count == 0)
        {
            throw new InvalidOperationException($"Unexpected process invocation: {executablePath} {string.Join(' ', arguments)}");
        }

        return Task.FromResult(_handlers.Dequeue()(executablePath, arguments));
    }
}