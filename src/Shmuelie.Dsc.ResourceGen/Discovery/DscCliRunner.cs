using System.Diagnostics;
using System.Text.Json;
using Shmuelie.Dsc.ResourceGen.Models;

namespace Shmuelie.Dsc.ResourceGen.Discovery;

/// <summary>
/// Discovers locally installed DSC v3 resources and retrieves their JSON schemas via <c>dsc.exe</c>.
/// </summary>
internal sealed class DscCliRunner
{
    private readonly string _dscExecutable;
    private readonly TimeSpan _commandTimeout;

    /// <summary>
    /// Initializes a new instance of the <see cref="DscCliRunner"/> class.
    /// </summary>
    internal DscCliRunner(string dscExecutable = "dsc", TimeSpan? commandTimeout = null)
    {
        _dscExecutable = dscExecutable;
        _commandTimeout = commandTimeout ?? TimeSpan.FromSeconds(20);
    }

    /// <summary>
    /// Lists non-adapter DSC resources matching <paramref name="filter"/> and fetches their JSON schemas.
    /// </summary>
    internal IReadOnlyList<ResourceSchemaInput> FetchSchemas(
        string? filter,
        IList<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(warnings);

        string listArgs = string.IsNullOrWhiteSpace(filter)
            ? "resource list -o json"
            : $"resource list -o json \"{filter}\"";

        (int exitCode, string stdout, string stderr) = RunDsc(listArgs);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"Failed to run '{_dscExecutable} {listArgs}' (exit {exitCode}): {stderr}".Trim());
        }

        List<DscResourceListEntry> entries = ParseResourceList(stdout);
        List<ResourceSchemaInput> inputs = [];

        foreach (DscResourceListEntry entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Type))
            {
                continue;
            }

            if (string.Equals(entry.Kind, "adapter", StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Kind, "importer", StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"Skipping {entry.Kind} '{entry.Type}'.");
                continue;
            }

            if (TryFetchSchema(entry.Type, out string? schemaJson, out string? error))
            {
                inputs.Add(new ResourceSchemaInput
                {
                    ResourceType = entry.Type,
                    SchemaJson = schemaJson!
                });
            }
            else
            {
                warnings.Add($"Skipping '{entry.Type}': {error}");
            }
        }

        return inputs;
    }

    /// <summary>
    /// Fetches the JSON schema for a single DSC resource type via <c>dsc resource schema -r &lt;type&gt;</c>.
    /// </summary>
    internal bool TryFetchSchema(string resourceType, out string? schemaJson, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceType);

        (int exitCode, string stdout, string stderr) = RunDsc($"resource schema -o json -r \"{resourceType}\"");
        if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
        {
            schemaJson = null;
            error = string.IsNullOrWhiteSpace(stderr)
                ? $"dsc exited with code {exitCode}."
                : stderr.Trim();
            return false;
        }

        schemaJson = stdout.Trim();
        error = null;
        return true;
    }

    internal static List<DscResourceListEntry> ParseResourceList(string rawOutput)
    {
        if (string.IsNullOrWhiteSpace(rawOutput))
        {
            return [];
        }

        string trimmed = rawOutput.Trim();
        if (trimmed.StartsWith('['))
        {
            IReadOnlyList<DscResourceListEntry>? array = JsonSerializer.Deserialize(
                trimmed,
                ResourceGenJsonContext.Default.IReadOnlyListDscResourceListEntry);
            return array is null ? [] : [.. array];
        }

        // `dsc resource list -o json` emits newline-delimited JSON objects (JSONL).
        List<DscResourceListEntry> results = [];
        foreach (string line in trimmed.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            DscResourceListEntry? item = JsonSerializer.Deserialize(line, ResourceGenJsonContext.Default.DscResourceListEntry);
            if (item is not null)
            {
                results.Add(item);
            }
        }

        return results;
    }

    private (int ExitCode, string Stdout, string Stderr) RunDsc(string arguments)
    {
        ProcessStartInfo startInfo = new(_dscExecutable, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start '{_dscExecutable}'.");

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit((int)_commandTimeout.TotalMilliseconds))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            throw new TimeoutException($"Command '{_dscExecutable} {arguments}' timed out after {_commandTimeout.TotalSeconds:F0}s.");
        }

        return (process.ExitCode, stdoutTask.GetAwaiter().GetResult(), stderrTask.GetAwaiter().GetResult());
    }
}
