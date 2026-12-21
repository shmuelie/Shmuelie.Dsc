using System.Text.Json;
using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class PythonRuntimeHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<PythonRuntimeProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.PythonRuntimeProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "PythonRuntime",
          "type": "object",
          "additionalProperties": false,
          "required": ["version"],
          "properties": {
            "version": {
              "type": "string",
              "pattern": "^\\d+\\.\\d+$",
              "description": "Target Python major.minor version tag (for example, '3.14')."
            },
            "executable": {
              "type": "string",
              "readOnly": true,
              "description": "Resolved path to the managed Python executable, or empty when absent."
            }
          }
        }
        """;

    public override string ResourceType => PythonRuntimeResource.ResourceType;

    public override string CommandName => "python-runtime";

    public override string Description => "Ensure a managed CPython runtime is installed via Python Install Manager (pymanager).";

    public override IReadOnlyList<string> Tags => ["DevTools", "Python", "PyManager"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static string? ParseManagedExecutable(string jsonLinesOutput, string version)
    {
        if (string.IsNullOrWhiteSpace(jsonLinesOutput))
        {
            return null;
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(jsonLinesOutput);
        string tagPattern = $"^{Regex.Escape(version)}(?:\\.|-|$)";
        Regex tagRegex = new(tagPattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

        foreach (string rawLine in clean.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] != '{')
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!TryGetStringProperty(root, "company", out string? company)
                    || !string.Equals(company, "PythonCore", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!TryGetStringProperty(root, "tag", out string? tag)
                    || tag is null
                    || !tagRegex.IsMatch(tag))
                {
                    continue;
                }

                if (!TryGetStringProperty(root, "executable", out string? executable)
                    || string.IsNullOrWhiteSpace(executable))
                {
                    continue;
                }

                return executable;
            }
            catch (JsonException)
            {
                // Ignore non-JSON diagnostic lines emitted alongside JSONL records.
            }
        }

        return null;
    }

    protected override async Task<PythonRuntimeProperties> GetCoreAsync(
        PythonRuntimeProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string? executable = await QueryManagedExecutableAsync(desired.Version, context, cancellationToken).ConfigureAwait(false);

        return new PythonRuntimeProperties
        {
            Version = desired.Version,
            Executable = executable ?? string.Empty,
        };
    }

    protected override async Task<DscResourceTestResult<PythonRuntimeProperties>> TestCoreAsync(
        PythonRuntimeProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        PythonRuntimeProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = !string.IsNullOrWhiteSpace(actual.Executable);
        return new DscResourceTestResult<PythonRuntimeProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["executable"]);
    }

    protected override async Task<DscResourceSetResult<PythonRuntimeProperties>> SetCoreAsync(
        PythonRuntimeProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        PythonRuntimeProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(before.Executable))
        {
            return new DscResourceSetResult<PythonRuntimeProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<PythonRuntimeProperties>(before, before, ["executable"]);
        }

        string pymanager = DevToolsHostFactory.ResolveWithRefresh(processRunner, "pymanager")
            ?? throw new InvalidOperationException(
                "Python Install Manager ('pymanager') is not installed or not found on PATH.");

        DscToolProcessResult installResult = await processRunner.RunAsync(
            pymanager,
            ["install", "-y", desired.Version],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!installResult.Found || installResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"pymanager install -y {desired.Version} failed (exit {installResult.ExitCode}): {DevToolsHostFactory.CombineOutput(installResult).Trim()}");
        }

        string? verifiedExecutable = await QueryManagedExecutableAsync(desired.Version, context, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(verifiedExecutable))
        {
            throw new InvalidOperationException(
                $"pymanager install -y {desired.Version} succeeded, but no managed PythonCore runtime matching '{desired.Version}' was reported by pymanager list.");
        }

        PythonRuntimeProperties after = new()
        {
            Version = desired.Version,
            Executable = verifiedExecutable,
        };

        return new DscResourceSetResult<PythonRuntimeProperties>(before, after, ["executable"]);
    }

    private async Task<string?> QueryManagedExecutableAsync(
        string version,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? pymanager = DevToolsHostFactory.ResolveWithRefresh(processRunner, "pymanager");
        if (pymanager is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "pymanager CLI was not found on PATH; reporting runtime absent.", cancellationToken).ConfigureAwait(false);
            return null;
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            pymanager,
            ["list", "--only-managed", "-f=jsonl", version],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"pymanager list --only-managed -f=jsonl {version} failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        return ParseManagedExecutable(result.StandardOutput, version);
    }

    private static bool TryGetStringProperty(JsonElement obj, string propertyName, out string? value)
    {
        if (obj.TryGetProperty(propertyName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            value = prop.GetString();
            return true;
        }

        value = null;
        return false;
    }

    private static void ValidateInput(PythonRuntimeProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Version))
        {
            throw new DscResourceInputException("Property 'version' is required and cannot be empty.");
        }

        if (!VersionRegex().IsMatch(desired.Version))
        {
            throw new DscResourceInputException(
                $"Property 'version' must be a major.minor version such as '3.14' (got '{desired.Version}').");
        }
    }

    [GeneratedRegex(@"^\d+\.\d+$")]
    private static partial Regex VersionRegex();
}