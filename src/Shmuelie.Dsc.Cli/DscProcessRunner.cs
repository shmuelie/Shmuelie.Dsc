using System.Diagnostics;
using System.Text;

namespace Shmuelie.Dsc.Cli;

/// <summary>
/// Describes a single <c>dsc</c> CLI process invocation.
/// </summary>
public sealed record DscProcessRequest
{
    /// <summary>
    /// Gets the executable path or command name to invoke.
    /// </summary>
    public required string ExecutablePath { get; init; }

    /// <summary>
    /// Gets the ordered list of command-line arguments.
    /// </summary>
    public required IReadOnlyList<string> Arguments { get; init; }

    /// <summary>
    /// Gets optional UTF-8 text to write to standard input, if any.
    /// </summary>
    public string? StandardInput { get; init; }

    /// <summary>
    /// Gets the optional working directory for the process.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Gets optional environment variable overrides applied to the child process.
    /// </summary>
    public IReadOnlyDictionary<string, string>? EnvironmentVariables { get; init; }
}

/// <summary>
/// Represents the raw exit code and captured output streams of a <c>dsc</c> CLI process invocation.
/// </summary>
/// <param name="ExitCode">The process exit code.</param>
/// <param name="StandardOutput">Captured UTF-8 standard output.</param>
/// <param name="StandardError">Captured UTF-8 standard error (including DSC trace lines).</param>
public sealed record DscProcessResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>
/// Abstraction for executing the <c>dsc</c> CLI process, enabling deterministic offline testing.
/// </summary>
public interface IDscProcessRunner
{
    /// <summary>
    /// Executes the process described by <paramref name="request"/> asynchronously.
    /// </summary>
    /// <param name="request">The process invocation parameters.</param>
    /// <param name="cancellationToken">A token to cancel and terminate the running process.</param>
    /// <returns>The captured process exit code, stdout, and stderr.</returns>
    Task<DscProcessResult> RunAsync(DscProcessRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IDscProcessRunner"/> backed by <see cref="Process"/>.
/// </summary>
public sealed class ProcessDscProcessRunner : IDscProcessRunner
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Gets a shared default <see cref="ProcessDscProcessRunner"/> instance.
    /// </summary>
    public static ProcessDscProcessRunner Default { get; } = new();

    /// <inheritdoc/>
    public async Task<DscProcessResult> RunAsync(DscProcessRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ExecutablePath);
        ArgumentNullException.ThrowIfNull(request.Arguments);

        ProcessStartInfo startInfo = new()
        {
            FileName = request.ExecutablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = request.StandardInput is not null,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        if (request.StandardInput is not null)
        {
            startInfo.StandardInputEncoding = Utf8NoBom;
        }

        if (!string.IsNullOrWhiteSpace(request.WorkingDirectory))
        {
            startInfo.WorkingDirectory = request.WorkingDirectory;
        }

        foreach (string arg in request.Arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (request.EnvironmentVariables is not null)
        {
            foreach (KeyValuePair<string, string> kvp in request.EnvironmentVariables)
            {
                startInfo.Environment[kvp.Key] = kvp.Value;
            }
        }

        using Process process = new() { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start process '{request.ExecutablePath}'.");
        }

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        if (request.StandardInput is not null)
        {
            await process.StandardInput.WriteAsync(request.StandardInput.AsMemory(), cancellationToken).ConfigureAwait(false);
            process.StandardInput.Close();
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }

            throw;
        }

        string stdout = await stdoutTask.ConfigureAwait(false);
        string stderr = await stderrTask.ConfigureAwait(false);

        return new DscProcessResult(process.ExitCode, stdout, stderr);
    }
}