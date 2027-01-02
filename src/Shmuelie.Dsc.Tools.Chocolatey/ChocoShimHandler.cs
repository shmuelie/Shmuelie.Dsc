using System.ComponentModel;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Chocolatey;

namespace Shmuelie.Dsc.Tools.Chocolatey;

internal sealed class ChocoShimHandler(IChocolateyPlatform platform, IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<ChocoShimProperties>(
        ShmuelieChocolateyResourcesJsonSerializerContext.Default.ChocoShimProperties)
{
    public override string ResourceType => ChocoShimResource.ResourceType;

    public override string CommandName => "choco-shim";

    public override string Description => "Manage Chocolatey executable shims using shimgen.exe on Windows.";

    public override IReadOnlyList<string> Tags => ["Windows", "Chocolatey", "Shim"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf | DscResourceCapabilities.Delete;

    public override bool HandlesExist => true;

    protected override async Task<ChocoShimProperties> GetCoreAsync(
        ChocoShimProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocolateyHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedInput input = ValidateInput(desired, requireTarget: false);
        if (!platform.FileExists(input.ShimPath))
        {
            return CreateState(desired, input, exists: false);
        }

        string? target = null;
        string? command = null;
        bool? gui = null;
        try
        {
            DscToolProcessResult result = await processRunner.RunAsync(
                input.ShimPath, ["--shimgen-noop"], TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            // Chocolatey's noop mode can exit with -1 even when it reports valid metadata.
            if (result.Found)
            {
                (target, command, gui) = ParseMetadata(ChocolateyHostFactory.CombineOutput(result));
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or TimeoutException)
        {
            await context.TraceAsync(
                DscMessageLevel.Information,
                $"Shim metadata unavailable for '{input.ShimPath}': {exception.Message}",
                cancellationToken).ConfigureAwait(false);
        }

        return CreateState(desired, input, exists: true, target, command, gui);
    }

    protected override async Task<DscResourceTestResult<ChocoShimProperties>> TestCoreAsync(
        ChocoShimProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocolateyHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedInput input = ValidateInput(desired, requireTarget: true);
        ChocoShimProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        List<string> diff = [];
        if (actual.Exist != input.Exist)
        {
            diff.Add("_exist");
        }
        else if (input.Exist)
        {
            if (actual.ResolvedTargetPath is not null
                && !StringComparer.OrdinalIgnoreCase.Equals(actual.ResolvedTargetPath, input.TargetPath))
            {
                diff.Add("targetPath");
            }

            if (actual.Gui is not null && actual.Gui != (desired.Gui ?? false))
            {
                diff.Add("gui");
            }

            if (actual.Command is not null
                && !StringComparer.Ordinal.Equals(actual.Command, desired.Command ?? string.Empty))
            {
                diff.Add("command");
            }
        }

        return new DscResourceTestResult<ChocoShimProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<ChocoShimProperties>> SetCoreAsync(
        ChocoShimProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ChocolateyHostFactory.EnsureWindows(platform, ResourceType);
        ValidatedInput input = ValidateInput(desired, requireTarget: true);
        DscResourceTestResult<ChocoShimProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<ChocoShimProperties>(test.ActualState, test.ActualState, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            await context.TraceAsync(
                DscMessageLevel.Information,
                $"WhatIf: would {(input.Exist ? "create or update" : "delete")} shim '{input.ShimPath}'.",
                cancellationToken).ConfigureAwait(false);
            ChocoShimProperties simulated = CreateState(
                desired, input, input.Exist, input.Exist ? input.TargetPath : null,
                input.Exist ? desired.Command ?? string.Empty : null,
                input.Exist ? desired.Gui ?? false : null);
            return new DscResourceSetResult<ChocoShimProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        if (input.Exist)
        {
            if (!platform.FileExists(input.ShimgenPath))
            {
                throw new FileNotFoundException($"Chocolatey shimgen.exe was not found at '{input.ShimgenPath}'.", input.ShimgenPath);
            }

            if (!platform.FileExists(input.TargetPath!))
            {
                throw new FileNotFoundException($"Parameter 'targetPath' executable '{input.TargetPath}' does not exist.", input.TargetPath);
            }

            List<string> arguments = ["--output", input.ShimPath, "--path", input.TargetPath!];
            if (desired.Command is not null)
            {
                arguments.AddRange(["--command", desired.Command]);
            }

            if (desired.Gui == true)
            {
                arguments.Add("--gui");
            }

            DscToolProcessResult result = await processRunner.RunAsync(
                input.ShimgenPath, arguments, TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
            if (!result.Found || result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"shimgen.exe failed for '{desired.Name}' (exit {result.ExitCode}): {ChocolateyHostFactory.CombineOutput(result).Trim()}");
            }
        }
        else
        {
            platform.DeleteFile(input.ShimPath);
        }

        DscResourceTestResult<ChocoShimProperties> after = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (!after.InDesiredState)
        {
            throw new InvalidOperationException(
                $"Shim '{input.ShimPath}' did not reach the desired state after set (differing properties: {string.Join(", ", after.DifferingProperties)}).");
        }

        return new DscResourceSetResult<ChocoShimProperties>(test.ActualState, after.ActualState, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        ChocoShimProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        await SetCoreAsync(desired with { Exist = false, TargetPath = null }, context, cancellationToken).ConfigureAwait(false);
    }

    internal static (string? Target, string? Command, bool? Gui) ParseMetadata(string output)
    {
        string? target = null;
        string? command = null;
        bool? gui = null;
        foreach (string rawLine in DscToolProcessRunner.StripAnsiSequences(output).Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("[shim]:", StringComparison.OrdinalIgnoreCase))
            {
                line = line["[shim]:".Length..].Trim();
            }

            int separator = line.StartsWith("is gui?", StringComparison.OrdinalIgnoreCase)
                ? line.IndexOf('?')
                : line.IndexOfAny([':', '=']);
            if (separator < 0)
            {
                continue;
            }

            string key = line[..separator].Trim();
            string value = line[(separator + 1)..].Trim();
            if (value.Length >= 2 && (value[0] is '"' or '\'') && value[^1] == value[0])
            {
                value = value[1..^1];
            }

            if (key.Equals("Target", StringComparison.OrdinalIgnoreCase)
                || key.Equals("path to executable", StringComparison.OrdinalIgnoreCase))
            {
                if (TryNormalizeWindowsPath(value, out string? normalizedTarget))
                {
                    target = normalizedTarget;
                }
            }
            else if (key.Equals("Command", StringComparison.OrdinalIgnoreCase)
                || key.Equals("command (optional)", StringComparison.OrdinalIgnoreCase))
            {
                command = value;
            }
            else if (key.Equals("IsGui", StringComparison.OrdinalIgnoreCase)
                || key.Equals("Is Gui", StringComparison.OrdinalIgnoreCase)
                || key.Equals("GUI", StringComparison.OrdinalIgnoreCase))
            {
                gui = bool.TryParse(value, out bool parsed) ? parsed : value switch { "1" => true, "0" => false, _ => null };
            }
        }

        return (target, command, gui);
    }

    private ValidatedInput ValidateInput(ChocoShimProperties desired, bool requireTarget)
    {
        string name = desired.Name;
        ValidateText(name, "name");
        if (name.StartsWith('-') || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) >= 0
            || name is "." or ".." || name.EndsWith('.') || name != name.Trim())
        {
            throw new DscResourceInputException(
                "Parameter 'name' must be a plain shim name without '.exe', path separators, invalid filename characters, surrounding whitespace, a trailing dot, or a leading '-'.");
        }

        string? environmentRoot = platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Process);
        if (string.IsNullOrWhiteSpace(environmentRoot))
        {
            environmentRoot = platform.GetEnvironmentVariable("ChocolateyInstall", EnvironmentVariableTarget.Machine);
        }

        string root = desired.InstallDirectory
            ?? (string.IsNullOrWhiteSpace(environmentRoot) ? ChocoInstallerProperties.DefaultInstallDirectory : environmentRoot);
        ValidateText(root, "installDirectory");
        root = NormalizePath(root, "installDirectory");
        bool exist = desired.Exist ?? true;
        string? target = desired.TargetPath;
        if (requireTarget && exist && target is null)
        {
            throw new DscResourceInputException("Parameter 'targetPath' is required when '_exist' is true.");
        }

        if (target is not null)
        {
            ValidateText(target, "targetPath");
            target = NormalizePath(target, "targetPath");
        }

        if (desired.Command is not null && desired.Command.Any(char.IsControl))
        {
            throw new DscResourceInputException("Parameter 'command' contains disallowed control characters.");
        }

        return new ValidatedInput(
            root,
            CombineWindowsPath(root, "bin", name + ".exe"),
            CombineWindowsPath(root, "tools", "shimgen.exe"),
            target,
            exist);
    }

    private static void ValidateText(string value, string property)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))
        {
            throw new DscResourceInputException($"Parameter '{property}' must be non-empty and contain no control characters.");
        }
    }

    private static string NormalizePath(string path, string property)
    {
        if (!TryNormalizeWindowsPath(path, out string? normalized))
        {
            throw new DscResourceInputException($"Parameter '{property}' must be a fully qualified path.");
        }

        return normalized!;
    }

    private static bool TryNormalizeWindowsPath(string path, out string? normalized)
    {
        normalized = null;
        string trimmed = path.Trim().Replace('/', '\\');
        if (trimmed.Length < 3 || trimmed.Any(char.IsControl))
        {
            return false;
        }

        string prefix;
        string remainder;
        bool isUnc = false;

        if (char.IsAsciiLetter(trimmed[0]) && trimmed[1] == ':' && trimmed[2] == '\\')
        {
            prefix = $"{trimmed[0]}:\\";
            remainder = trimmed[3..];
        }
        else if (trimmed.StartsWith(@"\\", StringComparison.Ordinal))
        {
            isUnc = true;
            string[] uncParts = trimmed[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (uncParts.Length < 2 || uncParts[0] is "." or ".." || uncParts[1] is "." or ".."
                || HasInvalidWindowsPathChars(uncParts[0]) || HasInvalidWindowsPathChars(uncParts[1]))
            {
                return false;
            }

            prefix = $@"\\{uncParts[0]}\{uncParts[1]}";
            remainder = uncParts.Length > 2 ? string.Join('\\', uncParts.Skip(2)) : string.Empty;
        }
        else
        {
            return false;
        }

        if (HasInvalidWindowsPathChars(remainder))
        {
            return false;
        }

        List<string> segments = [];
        foreach (string segment in remainder.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }

                continue;
            }

            segments.Add(segment);
        }

        if (segments.Count == 0)
        {
            normalized = prefix;
            return true;
        }

        normalized = isUnc
            ? $"{prefix}\\{string.Join('\\', segments)}"
            : $"{prefix}{string.Join('\\', segments)}";
        return true;
    }

    private static bool HasInvalidWindowsPathChars(string value) =>
        value.IndexOfAny(['<', '>', '"', '|', '?', '*', ':']) >= 0;

    private static string CombineWindowsPath(string root, params string[] parts)
    {
        string trimmedRoot = root.TrimEnd('\\');
        return $"{trimmedRoot}\\{string.Join('\\', parts)}";
    }

    private static ChocoShimProperties CreateState(
        ChocoShimProperties desired,
        ValidatedInput input,
        bool exists,
        string? target = null,
        string? command = null,
        bool? gui = null) =>
        new()
        {
            Name = desired.Name,
            InstallDirectory = input.Root,
            Exist = exists,
            ShimPath = input.ShimPath,
            TargetPath = target,
            ResolvedTargetPath = target,
            Command = command,
            Gui = gui,
        };

    private sealed record ValidatedInput(string Root, string ShimPath, string ShimgenPath, string? TargetPath, bool Exist);
}