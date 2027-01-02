using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Tools.VisualStudio;

internal sealed partial class VsWhereHelper(IDscToolProcessRunner processRunner, IVsEnvironment vsEnvironment)
{
    internal sealed record VsInstanceInfo(
        string InstanceId,
        string InstallationPath,
        Version InstallationVersion,
        string ChannelId,
        string ProductPath,
        bool IsComplete,
        bool IsLaunchable,
        bool IsRebootRequired);

    internal async Task<VsInstanceInfo?> FindInstanceAsync(
        string productId,
        string channelId,
        string? installPath,
        CancellationToken cancellationToken,
        bool allowVersionPrefix = false,
        bool utf8 = false)
    {
        DscToolProcessRunner.ValidateShellSafeArgument(productId, "productId");
        string? vsWhere = vsEnvironment.ResolveVsWherePath();
        if (string.IsNullOrWhiteSpace(vsWhere))
        {
            return null;
        }

        List<string> arguments = ["-products", productId, "-all", "-prerelease", "-format", "json"];
        if (utf8)
        {
            arguments.Add("-utf8");
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            vsWhere, arguments, TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Visual Studio instance discovery failed (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }

        return SelectBestInstance(result.StandardOutput, channelId, installPath, allowVersionPrefix);
    }

    internal static VsInstanceInfo? SelectBestInstance(
        string vsWhereJson,
        string channelId,
        string? installPath = null,
        bool allowVersionPrefix = false)
    {
        string? normalizedPath = installPath is null ? null : NormalizeDirectoryPath(installPath);
        Regex? prefixRegex = allowVersionPrefix && VersionPrefixRegex().IsMatch(channelId)
            ? new Regex($"^{Regex.Escape(channelId)}(?:\\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            : null;

        return ParseInstances(vsWhereJson)
            .Where(instance =>
                (string.Equals(instance.ChannelId, channelId, StringComparison.OrdinalIgnoreCase)
                    || (prefixRegex is not null && prefixRegex.IsMatch(instance.InstallationVersion.ToString())))
                && (normalizedPath is null
                    || string.Equals(NormalizeDirectoryPath(instance.InstallationPath), normalizedPath, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(instance => instance.IsComplete && !instance.IsRebootRequired && instance.IsLaunchable)
            .ThenByDescending(instance => instance.IsLaunchable)
            .ThenByDescending(instance => instance.IsComplete)
            .ThenByDescending(instance => !instance.IsRebootRequired)
            .ThenByDescending(instance => instance.InstallationVersion)
            .FirstOrDefault();
    }

    internal async Task<IReadOnlyList<VsInstanceInfo>> FindInstancesAsync(
        string? productId,
        string? channelId,
        bool allInstances,
        CancellationToken cancellationToken)
    {
        string product = productId ?? "*";
        DscToolProcessRunner.ValidateShellSafeArgument(product, "productId");
        string? vsWhere = vsEnvironment.ResolveVsWherePath();
        if (string.IsNullOrWhiteSpace(vsWhere))
        {
            return [];
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            vsWhere, ["-products", product, "-all", "-prerelease", "-format", "json", "-utf8"],
            TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Visual Studio instance discovery failed (exit {result.ExitCode}): {VisualStudioHostFactory.CombineOutput(result).Trim()}");
        }

        Regex? prefix = channelId is not null && VersionPrefixRegex().IsMatch(channelId)
            ? new Regex($"^{Regex.Escape(channelId)}(?:\\.|$)", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
            : null;
        IEnumerable<VsInstanceInfo> matches = ParseInstances(result.StandardOutput)
            .Where(instance => channelId is null
                || string.Equals(instance.ChannelId, channelId, StringComparison.OrdinalIgnoreCase)
                || (prefix is not null && prefix.IsMatch(instance.InstallationVersion.ToString())))
            .OrderByDescending(instance => instance.IsComplete && !instance.IsRebootRequired && instance.IsLaunchable)
            .ThenByDescending(instance => instance.IsLaunchable)
            .ThenByDescending(instance => instance.IsComplete)
            .ThenByDescending(instance => !instance.IsRebootRequired)
            .ThenByDescending(instance => instance.InstallationVersion)
            .DistinctBy(instance => instance.InstanceId, StringComparer.OrdinalIgnoreCase);
        return (allInstances ? matches : matches.Take(1)).ToArray();
    }

    internal static IReadOnlyList<VsInstanceInfo> ParseInstances(string vsWhereJson)
    {
        string clean = DscToolProcessRunner.StripAnsiSequences(vsWhereJson).Trim();
        if (clean.Length == 0)
        {
            return [];
        }

        using JsonDocument doc = JsonDocument.Parse(clean);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        List<VsInstanceInfo> instances = [];
        foreach (JsonElement inst in doc.RootElement.EnumerateArray())
        {
            if (inst.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            string? instanceId = TryGetString(inst, "instanceId");
            string? installationPath = TryGetString(inst, "installationPath");
            if (string.IsNullOrWhiteSpace(instanceId)
                || string.IsNullOrWhiteSpace(installationPath)
                || !Version.TryParse(TryGetString(inst, "installationVersion"), out Version? version))
            {
                continue;
            }

            string? productPath = TryGetString(inst, "productPath");
            if (string.IsNullOrWhiteSpace(productPath))
            {
                productPath = Path.Combine(installationPath, "Common7", "IDE", "devenv.exe");
            }

            instances.Add(new VsInstanceInfo(
                instanceId,
                installationPath,
                version,
                TryGetString(inst, "channelId") ?? string.Empty,
                productPath,
                TryGetBool(inst, "isComplete", true),
                TryGetBool(inst, "isLaunchable", true),
                TryGetBool(inst, "isRebootRequired", false)));
        }

        return instances;
    }

    internal static string NormalizeDirectoryPath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));

    private static string? TryGetString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool TryGetBool(JsonElement obj, string name, bool defaultValue) =>
        obj.TryGetProperty(name, out JsonElement property) && property.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? property.GetBoolean()
            : defaultValue;

    [GeneratedRegex(@"^(\d+)(?:\.(\d+))?$")]
    private static partial Regex VersionPrefixRegex();
}