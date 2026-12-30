using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.WinGet;

namespace Shmuelie.Dsc.Tools.WinGet;

internal sealed record WinGetPinEntry(
    string Id,
    string Source,
    string PinType,
    string? PinnedVersion);

internal sealed class WinGetPinHandler(
    IWinGetPlatform platform,
    IDscToolProcessRunner processRunner)
    : DscSchemaResourceHandlerBase<WinGetPinProperties>(
        ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinProperties),
      IDscResourceHandler
{
    public override string ResourceType => WinGetPinResource.ResourceType;

    public override string CommandName => "winget-pin";

    public override string Description => "Manage Windows Package Manager (winget) package pins.";

    public override IReadOnlyList<string> Tags => ["Windows", "WinGet", "Pin"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    internal static IReadOnlyList<WinGetPinEntry> ParsePinList(string output)
    {
        List<WinGetPinEntry> entries = [];
        if (string.IsNullOrWhiteSpace(output))
        {
            return entries;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.None);

        int separatorIdx = -1;
        for (int i = 1; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.Length >= 5 && trimmed.All(static c => c == '-'))
            {
                separatorIdx = i;
                break;
            }
        }

        if (separatorIdx < 1)
        {
            return entries;
        }

        string header = lines[separatorIdx - 1];
        int idCol = header.IndexOf("Id", StringComparison.OrdinalIgnoreCase);
        int versionCol = header.IndexOf("Version", StringComparison.OrdinalIgnoreCase);
        int sourceCol = header.IndexOf("Source", StringComparison.OrdinalIgnoreCase);
        int pinTypeCol = header.IndexOf("Pin type", StringComparison.OrdinalIgnoreCase);
        int pinnedVerCol = header.IndexOf("Pinned version", StringComparison.OrdinalIgnoreCase);

        if (idCol < 0 || pinTypeCol < 0)
        {
            return entries;
        }

        for (int i = separatorIdx + 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.Length <= idCol)
            {
                continue;
            }

            string id = SliceColumn(line, idCol, versionCol > idCol ? versionCol : sourceCol);
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            string source = sourceCol >= 0 ? SliceColumn(line, sourceCol, pinTypeCol) : "winget";
            if (string.IsNullOrEmpty(source))
            {
                source = "winget";
            }

            string rawPinType = SliceColumn(line, pinTypeCol, pinnedVerCol > pinTypeCol ? pinnedVerCol : line.Length);
            string pinType = NormalizePinTypeOrFallback(rawPinType);
            string? pinnedVersion = pinnedVerCol > pinTypeCol
                ? NullIfEmpty(SliceColumn(line, pinnedVerCol, line.Length))
                : null;

            entries.Add(new WinGetPinEntry(id, source, pinType, pinnedVersion));
        }

        return entries;
    }

    protected override async Task<WinGetPinProperties> GetCoreAsync(
        WinGetPinProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        (string source, string pinType) = ValidateInput(desired, requireGatingVersion: false);

        string? winget = WinGetHostFactory.ResolveWinGet(processRunner);
        if (winget is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "winget.exe was not found on PATH; reporting _exist=false.", cancellationToken).ConfigureAwait(false);
            return CreateAbsentState(desired, source, pinType);
        }

        IReadOnlyList<WinGetPinEntry> pins = await ListPinsAsync(winget, cancellationToken).ConfigureAwait(false);
        WinGetPinEntry? match = pins.FirstOrDefault(p =>
            string.Equals(p.Id, desired.Id, StringComparison.OrdinalIgnoreCase)
            && string.Equals(p.Source, source, StringComparison.OrdinalIgnoreCase));

        if (match is null)
        {
            return CreateAbsentState(desired, source, pinType);
        }

        return new WinGetPinProperties
        {
            Id = desired.Id,
            Source = match.Source,
            PinType = match.PinType,
            Version = match.PinnedVersion,
            Installed = desired.Installed ?? false,
            Exist = true,
        };
    }

    protected override async Task<DscResourceTestResult<WinGetPinProperties>> TestCoreAsync(
        WinGetPinProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        (string source, string pinType) = ValidateInput(desired, requireGatingVersion: (desired.Exist ?? true));
        WinGetPinProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (!desiredExist)
        {
            if (actual.Exist == true)
            {
                diff.Add("_exist");
            }

            return new DscResourceTestResult<WinGetPinProperties>(actual, diff.Count == 0, diff);
        }

        if (actual.Exist != true)
        {
            diff.Add("_exist");
            return new DscResourceTestResult<WinGetPinProperties>(actual, false, diff);
        }

        if (!string.Equals(actual.Source, source, StringComparison.OrdinalIgnoreCase))
        {
            diff.Add("source");
        }

        if (!string.Equals(actual.PinType, pinType, StringComparison.OrdinalIgnoreCase))
        {
            diff.Add("pinType");
        }

        if (string.Equals(pinType, "Gating", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(actual.Version, desired.Version, StringComparison.OrdinalIgnoreCase))
        {
            diff.Add("version");
        }

        return new DscResourceTestResult<WinGetPinProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<WinGetPinProperties>> SetCoreAsync(
        WinGetPinProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        (string source, string pinType) = ValidateInput(desired, requireGatingVersion: (desired.Exist ?? true));
        DscResourceTestResult<WinGetPinProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<WinGetPinProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            WinGetPinProperties simulated = desiredExist
                ? new WinGetPinProperties
                {
                    Id = desired.Id,
                    Source = source,
                    PinType = pinType,
                    Version = string.Equals(pinType, "Gating", StringComparison.OrdinalIgnoreCase) ? desired.Version : null,
                    Installed = desired.Installed ?? false,
                    Exist = true,
                }
                : CreateAbsentState(desired, source, pinType);
            return new DscResourceSetResult<WinGetPinProperties>(test.ActualState, simulated, test.DifferingProperties);
        }

        string winget = WinGetHostFactory.ResolveWinGet(processRunner)
            ?? throw new InvalidOperationException("winget.exe is not installed or not found on PATH.");

        if (desiredExist)
        {
            await AddPinAsync(winget, desired.Id, source, pinType, desired.Version, desired.Installed ?? false, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await RemovePinAsync(winget, desired.Id, source, cancellationToken).ConfigureAwait(false);
        }

        WinGetPinProperties after = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        return new DscResourceSetResult<WinGetPinProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override async Task DeleteCoreAsync(
        WinGetPinProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        (string source, _) = ValidateInput(desired, requireGatingVersion: false);
        WinGetPinProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (actual.Exist != true)
        {
            return;
        }

        string winget = WinGetHostFactory.ResolveWinGet(processRunner)
            ?? throw new InvalidOperationException("winget.exe is not installed or not found on PATH.");
        await RemovePinAsync(winget, desired.Id, source, cancellationToken).ConfigureAwait(false);
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        return ExportAllAsync(context, cancellationToken);
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        WinGetPinProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WinGetHostFactory.EnsureWindows(platform, ResourceType);
        return ExportAllAsync(context, cancellationToken);
    }

    private async Task<DscConfigurationDocument> ExportAllAsync(
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? winget = WinGetHostFactory.ResolveWinGet(processRunner);
        if (winget is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "winget.exe was not found on PATH; exporting 0 pins.", cancellationToken).ConfigureAwait(false);
            return new DscConfigurationDocument { Schema = WinGetHostFactory.ExportDocumentSchemaUri, Resources = [] };
        }

        IReadOnlyList<WinGetPinEntry> pins = await ListPinsAsync(winget, cancellationToken).ConfigureAwait(false);
        List<DscConfigurationResource> resources = new(pins.Count);
        foreach (WinGetPinEntry pin in pins.OrderBy(static p => p.Id, StringComparer.OrdinalIgnoreCase))
        {
            WinGetPinResource res = new()
            {
                Name = $"winget-pin-{pin.Id}",
                Properties = new WinGetPinProperties
                {
                    Id = pin.Id,
                    Source = pin.Source,
                    PinType = pin.PinType,
                    Version = pin.PinnedVersion,
                    Exist = true,
                },
            };
            resources.Add(DscConfigurationResource.FromResource(
                res,
                ShmuelieWinGetResourcesJsonSerializerContext.Default.WinGetPinResource));
        }

        return new DscConfigurationDocument
        {
            Schema = WinGetHostFactory.ExportDocumentSchemaUri,
            Resources = resources,
        };
    }

    private async Task<IReadOnlyList<WinGetPinEntry>> ListPinsAsync(string winget, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            winget,
            ["pin", "list", "--accept-source-agreements"],
            timeout: TimeSpan.FromSeconds(60),
            cancellationToken).ConfigureAwait(false);

        string combined = WinGetHostFactory.CombineOutput(result);
        if (!result.Found)
        {
            throw new InvalidOperationException($"Failed to invoke winget.exe: {combined.Trim()}");
        }

        if (result.ExitCode != 0)
        {
            if (combined.Contains("no pins", StringComparison.OrdinalIgnoreCase)
                || combined.Contains("There are no pins configured", StringComparison.OrdinalIgnoreCase))
            {
                return [];
            }

            throw new InvalidOperationException($"winget pin list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        return ParsePinList(result.StandardOutput);
    }

    private async Task AddPinAsync(
        string winget,
        string id,
        string source,
        string pinType,
        string? version,
        bool installed,
        CancellationToken cancellationToken)
    {
        List<string> args = ["pin", "add", "--id", id, "--exact", "--source", source, "--force", "--accept-source-agreements"];
        if (installed)
        {
            args.Add("--installed");
        }

        if (string.Equals(pinType, "Blocking", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("--blocking");
        }
        else if (string.Equals(pinType, "Gating", StringComparison.OrdinalIgnoreCase))
        {
            args.Add("--version");
            args.Add(version!);
        }

        DscToolProcessResult result = await processRunner.RunAsync(winget, args, timeout: TimeSpan.FromSeconds(60), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"winget pin add for '{id}' failed (exit {result.ExitCode}): {WinGetHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private async Task RemovePinAsync(string winget, string id, string source, CancellationToken cancellationToken)
    {
        DscToolProcessResult result = await processRunner.RunAsync(
            winget,
            ["pin", "remove", "--id", id, "--exact", "--source", source, "--accept-source-agreements"],
            timeout: TimeSpan.FromSeconds(60),
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"winget pin remove for '{id}' failed (exit {result.ExitCode}): {WinGetHostFactory.CombineOutput(result).Trim()}");
        }
    }

    private static WinGetPinProperties CreateAbsentState(WinGetPinProperties desired, string source, string pinType) =>
        new()
        {
            Id = desired.Id,
            Source = source,
            PinType = pinType,
            Version = desired.Version,
            Installed = desired.Installed ?? false,
            Exist = false,
        };

    private static string SliceColumn(string line, int start, int endExclusive)
    {
        if (start >= line.Length)
        {
            return string.Empty;
        }

        int len = Math.Min(endExclusive, line.Length) - start;
        return len <= 0 ? string.Empty : line.Substring(start, len).Trim();
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string NormalizePinTypeOrFallback(string raw)
    {
        if (string.Equals(raw, "Blocking", StringComparison.OrdinalIgnoreCase))
        {
            return "Blocking";
        }

        if (string.Equals(raw, "Gating", StringComparison.OrdinalIgnoreCase))
        {
            return "Gating";
        }

        return "Pinning";
    }

    private static (string Source, string PinType) ValidateInput(WinGetPinProperties desired, bool requireGatingVersion)
    {
        ValidateNonOption(desired.Id, "id");
        string source = desired.Source ?? "winget";
        ValidateNonOption(source, "source");

        string rawPinType = desired.PinType ?? "Pinning";
        string pinType;
        if (string.Equals(rawPinType, "Pinning", StringComparison.OrdinalIgnoreCase))
        {
            pinType = "Pinning";
        }
        else if (string.Equals(rawPinType, "Blocking", StringComparison.OrdinalIgnoreCase))
        {
            pinType = "Blocking";
        }
        else if (string.Equals(rawPinType, "Gating", StringComparison.OrdinalIgnoreCase))
        {
            pinType = "Gating";
        }
        else
        {
            throw new DscResourceInputException($"Parameter 'pinType' value '{desired.PinType}' must be 'Pinning', 'Blocking', or 'Gating'.");
        }

        if (requireGatingVersion && string.Equals(pinType, "Gating", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(desired.Version))
        {
            throw new DscResourceInputException("Parameter 'version' is required when 'pinType' is 'Gating'.");
        }

        if (desired.Version is not null)
        {
            ValidateNonOption(desired.Version, "version");
        }

        return (source, pinType);
    }

    private static void ValidateNonOption(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DscResourceInputException($"Parameter '{name}' must be a non-empty string.");
        }

        if (value.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException($"Parameter '{name}' cannot start with '-'.");
        }

        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException($"Parameter '{name}' contains disallowed control characters.");
            }
        }
    }
}