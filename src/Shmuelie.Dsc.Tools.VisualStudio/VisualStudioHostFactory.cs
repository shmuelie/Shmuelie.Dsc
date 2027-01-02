using System.Diagnostics;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal interface IVisualStudioPlatform
{
    bool IsWindows { get; }
}

internal sealed class DefaultVisualStudioPlatform : IVisualStudioPlatform
{
    public static DefaultVisualStudioPlatform Shared { get; } = new();

    public bool IsWindows => OperatingSystem.IsWindows();
}

internal interface IVsEnvironment
{
    string? ResolveVsWherePath();

    string? ResolveVsInstallerPath();

    string? ResolveSetupExePath();

    Task WaitForActiveSetupProcessesAsync(TimeSpan timeout, CancellationToken cancellationToken);

    Task<DscToolProcessResult> RunSetupProcessAsync(
        string setupExePath,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    string GetVsInstancesRootPath();

    bool IsDevenvRunning(string devenvPath);

    string GetDefaultLocalAppDataDir();
}

internal sealed class DefaultVsEnvironment(IDscToolProcessRunner processRunner) : IVsEnvironment
{
    public string? ResolveVsWherePath()
    {
        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            string candidate = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vswhere.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? resolved = processRunner.ResolveExecutable("vswhere");
        if (resolved is not null)
        {
            return resolved;
        }

        processRunner.RefreshProcessPath();
        return processRunner.ResolveExecutable("vswhere");
    }

    public string? ResolveVsInstallerPath()
    {
        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            string candidate = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "vs_installer.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? vswhere = ResolveVsWherePath();
        if (!string.IsNullOrWhiteSpace(vswhere))
        {
            string? dir = Path.GetDirectoryName(vswhere);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                string sibling = Path.Combine(dir, "vs_installer.exe");
                if (File.Exists(sibling))
                {
                    return sibling;
                }
            }
        }

        return processRunner.ResolveExecutable("vs_installer");
    }

    public string? ResolveSetupExePath()
    {
        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(programFilesX86))
        {
            string candidate = Path.Combine(programFilesX86, "Microsoft Visual Studio", "Installer", "setup.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        string? vswhere = ResolveVsWherePath();
        if (!string.IsNullOrWhiteSpace(vswhere))
        {
            string? directory = Path.GetDirectoryName(vswhere);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                string sibling = Path.Combine(directory, "setup.exe");
                if (File.Exists(sibling))
                {
                    return sibling;
                }
            }
        }

        return processRunner.ResolveExecutable("setup.exe");
    }

    public async Task WaitForActiveSetupProcessesAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutSource = new(timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeoutSource.Token);
        try
        {
            while (true)
            {
                linkedSource.Token.ThrowIfCancellationRequested();
                Process[] processes = Process.GetProcessesByName("setup");
                try
                {
                    if (processes.Length == 0)
                    {
                        return;
                    }

                    foreach (Process process in processes)
                    {
                        try
                        {
                            await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
                        }
                        catch (InvalidOperationException)
                        {
                            // A setup process may exit between enumeration and opening its handle.
                        }
                    }
                }
                finally
                {
                    foreach (Process process in processes)
                    {
                        process.Dispose();
                    }
                }
            }
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Timed out waiting for active Visual Studio Installer setup processes to exit.", ex);
        }
    }

    public async Task<DscToolProcessResult> RunSetupProcessAsync(
        string setupExePath,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ProcessStartInfo startInfo = new(setupExePath)
        {
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        if (!process.Start())
        {
            return new DscToolProcessResult(-1, string.Empty, "Could not start Visual Studio Installer setup.exe.", false);
        }

        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeoutSource = new(timeout);
        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, timeoutSource.Token);
        try
        {
            await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process may have exited concurrently with cancellation.
            }

            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            throw new TimeoutException(
                $"Visual Studio Installer setup.exe timed out after {timeout.TotalSeconds} seconds. stdout: {stdout.Result} stderr: {stderr.Result}", ex);
        }

        await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        return new DscToolProcessResult(process.ExitCode, stdout.Result, stderr.Result, true);
    }

    public string GetVsInstancesRootPath()
    {
        string? programData = Environment.GetEnvironmentVariable("ProgramData");
        if (string.IsNullOrWhiteSpace(programData))
        {
            programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        }

        return Path.Combine(programData, "Microsoft", "VisualStudio", "Packages", "_Instances");
    }

    public bool IsDevenvRunning(string devenvPath)
    {
        string targetFull = Path.GetFullPath(devenvPath);
        foreach (Process proc in Process.GetProcessesByName("devenv"))
        {
            try
            {
                string? procPath = proc.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(procPath)
                    && string.Equals(Path.GetFullPath(procPath), targetFull, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                // Ignore inaccessible processes owned by other sessions.
            }
            finally
            {
                proc.Dispose();
            }
        }

        return false;
    }

    public string GetDefaultLocalAppDataDir()
    {
        string? envVal = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (!string.IsNullOrWhiteSpace(envVal))
        {
            return envVal;
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }
}

internal static class VisualStudioHostFactory
{
    public const string ExecutableName = "shmuelie-dsc-vs";

    public static DscResourceHost Create(
        IVisualStudioPlatform? platform = null,
        IDscToolProcessRunner? processRunner = null,
        IVsEnvironment? vsEnvironment = null,
        HttpClient? httpClient = null)
    {
        IVisualStudioPlatform effectivePlatform = platform ?? DefaultVisualStudioPlatform.Shared;
        IDscToolProcessRunner effectiveRunner = processRunner ?? DscToolProcessRunner.Shared;
        IVsEnvironment effectiveVsEnv = vsEnvironment ?? new DefaultVsEnvironment(effectiveRunner);
        string version = typeof(VisualStudioHostFactory).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        return new DscResourceHostBuilder(ExecutableName, version)
            .AddResource(new VsSettingsHandler(effectivePlatform, effectiveRunner, effectiveVsEnv))
            .AddResource(new VsExtensionHandler(effectivePlatform, effectiveRunner, effectiveVsEnv, httpClient))
            .AddResource(new VsExtensionListHandler(effectivePlatform, effectiveRunner, effectiveVsEnv, httpClient))
            .AddResource(new VsComponentsHandler(effectivePlatform, effectiveRunner, effectiveVsEnv))
            .AddResource(new VsInstanceHandler(effectivePlatform, effectiveRunner, effectiveVsEnv))
            .Build();
    }

    internal static void EnsureWindows(IVisualStudioPlatform platform, string resourceName)
    {
        if (!platform.IsWindows)
        {
            throw new DscResourceUnsupportedException(
                $"DSC resource '{resourceName}' is supported on Windows only.");
        }
    }

    internal static string CombineOutput(DscToolProcessResult result)
    {
        if (string.IsNullOrEmpty(result.StandardError))
        {
            return result.StandardOutput;
        }

        if (string.IsNullOrEmpty(result.StandardOutput))
        {
            return result.StandardError;
        }

        return string.Concat(result.StandardOutput, "\n", result.StandardError);
    }
}