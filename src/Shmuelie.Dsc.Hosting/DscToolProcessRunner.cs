using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Shmuelie.Dsc.Hosting;

/// <summary>
/// Represents the outcome of running an external CLI tool via <see cref="IDscToolProcessRunner"/>.
/// </summary>
public sealed record DscToolProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool Found);

/// <summary>
/// Abstraction for running external CLI tools cleanly and deterministically in DSC resource handlers.
/// </summary>
public interface IDscToolProcessRunner
{
    /// <summary>
    /// Refreshes the current process <c>PATH</c> from Machine and User environment settings on Windows.
    /// </summary>
    void RefreshProcessPath();

    /// <summary>
    /// Resolves an executable name on <c>PATH</c>, or returns <see langword="null"/> when not found.
    /// </summary>
    string? ResolveExecutable(string executableName);

    /// <summary>
    /// Executes <paramref name="executablePath"/> with discrete <paramref name="arguments"/>.
    /// </summary>
    Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken);
}

/// <summary>
/// Default <see cref="IDscToolProcessRunner"/> implementation using <see cref="ProcessStartInfo.ArgumentList"/>,
/// Windows Machine+User <c>PATH</c> refresh, ANSI escape stripping, and shell-metacharacter validation.
/// </summary>
public sealed partial class DscToolProcessRunner : IDscToolProcessRunner
{
    private static readonly char[] CmdMetacharacters = ['&', '|', '<', '>', '^', '%', '!', '\r', '\n', '\0'];

    /// <summary>
    /// Gets the default shared <see cref="DscToolProcessRunner"/> instance.
    /// </summary>
    public static DscToolProcessRunner Shared { get; } = new();

    /// <summary>
    /// Strips ANSI / VT escape sequences from <paramref name="text"/>.
    /// </summary>
    public static string StripAnsiSequences(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return AnsiEscapeRegex().Replace(text, string.Empty);
    }

    /// <summary>
    /// Checks whether <paramref name="token"/> appears as a standalone whitespace/punctuation-delimited token
    /// in <paramref name="output"/> after stripping ANSI escape sequences.
    /// </summary>
    public static bool ContainsWholeToken(string output, string token, StringComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        string clean = StripAnsiSequences(output);
        int startIndex = 0;
        while (startIndex <= clean.Length - token.Length)
        {
            int idx = clean.IndexOf(token, startIndex, comparison);
            if (idx < 0)
            {
                return false;
            }

            bool leftBoundary = idx == 0 || IsTokenDelimiter(clean[idx - 1]);
            int endIdx = idx + token.Length;
            bool rightBoundary = endIdx == clean.Length || IsTokenDelimiter(clean[endIdx]);
            if (leftBoundary && rightBoundary)
            {
                return true;
            }

            startIndex = idx + 1;
        }

        return false;
    }

    /// <summary>
    /// Validates that <paramref name="value"/> does not contain control characters or <c>cmd.exe</c> metacharacters
    /// that could cause unintended command execution when invoking <c>.cmd</c>/<c>.bat</c> shims on Windows.
    /// </summary>
    public static void ValidateShellSafeArgument(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        if (value.IndexOfAny(CmdMetacharacters) >= 0)
        {
            throw new DscResourceInputException(
                $"Parameter '{parameterName}' contains disallowed shell metacharacters or control characters.");
        }
    }

    /// <inheritdoc/>
    public void RefreshProcessPath()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string? machinePath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine);
        string? userPath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User);
        string? currentPath = Environment.GetEnvironmentVariable("PATH");

        List<string> merged = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        void AppendSegments(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return;
            }

            foreach (string segment in raw.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (seen.Add(segment))
                {
                    merged.Add(segment);
                }
            }
        }

        AppendSegments(currentPath);
        AppendSegments(machinePath);
        AppendSegments(userPath);

        if (merged.Count > 0)
        {
            Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, merged));
        }
    }

    /// <inheritdoc/>
    public string? ResolveExecutable(string executableName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executableName);

        if (Path.IsPathRooted(executableName))
        {
            return File.Exists(executableName) ? executableName : null;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        string[] extensions = OperatingSystem.IsWindows()
            ? (Environment.GetEnvironmentVariable("PATHEXT")?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                ?? [".EXE", ".CMD", ".BAT", ".COM"])
            : [string.Empty];

        bool hasExtension = Path.HasExtension(executableName);

        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                continue;
            }

            if (hasExtension)
            {
                string direct = Path.Combine(dir, executableName);
                if (File.Exists(direct))
                {
                    return direct;
                }
            }
            else
            {
                foreach (string ext in extensions)
                {
                    string candidate = Path.Combine(dir, executableName + ext);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public async Task<DscToolProcessResult> RunAsync(
        string executablePath,
        IReadOnlyList<string> arguments,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(arguments);

        bool isBatchShim = OperatingSystem.IsWindows()
            && (executablePath.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
                || executablePath.EndsWith(".bat", StringComparison.OrdinalIgnoreCase));

        if (isBatchShim)
        {
            for (int i = 0; i < arguments.Count; i++)
            {
                if (arguments[i].IndexOfAny(CmdMetacharacters) >= 0)
                {
                    throw new DscResourceInputException(
                        $"Argument at index {i} contains characters unsafe for Windows batch shim '{Path.GetFileName(executablePath)}'.");
                }
            }
        }

        ProcessStartInfo psi = new()
        {
            FileName = executablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            CreateNoWindow = true
        };

        foreach (string arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using Process process = new() { StartInfo = psi };
        try
        {
            if (!process.Start())
            {
                return new DscToolProcessResult(-1, string.Empty, $"Failed to start '{executablePath}'.", Found: false);
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode is 2 or 3)
        {
            return new DscToolProcessResult(-1, string.Empty, ex.Message, Found: false);
        }
        catch (FileNotFoundException ex)
        {
            return new DscToolProcessResult(-1, string.Empty, ex.Message, Found: false);
        }

        using CancellationTokenSource? timeoutCts = timeout.HasValue
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : null;
        timeoutCts?.CancelAfter(timeout!.Value);
        CancellationToken effectiveCt = timeoutCts?.Token ?? cancellationToken;

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(effectiveCt);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(effectiveCt);

        try
        {
            await process.WaitForExitAsync(effectiveCt).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeout.HasValue && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Best-effort cleanup on timeout.
            }

            throw new TimeoutException($"Process '{executablePath}' did not exit within {timeout.Value.TotalSeconds:0.#} seconds.");
        }

        string stdout = await stdoutTask.ConfigureAwait(false);
        string stderr = await stderrTask.ConfigureAwait(false);
        return new DscToolProcessResult(process.ExitCode, stdout, stderr, Found: true);
    }

    private static bool IsTokenDelimiter(char c)
    {
        return char.IsWhiteSpace(c) || c is ',' or ';' or ':' or '(' or ')' or '[' or ']' or '"' or '\'' or '\t' or '\r' or '\n';
    }

    [GeneratedRegex(@"\x1B(?:\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(?:\x07|\x1B\\)|[@-Z\\-_])", RegexOptions.CultureInvariant)]
    private static partial Regex AnsiEscapeRegex();
}