using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class CopilotPluginHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<CopilotPluginProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotPluginProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "CopilotPlugin",
          "type": "object",
          "additionalProperties": false,
          "required": ["source"],
          "properties": {
            "source": {
              "type": "string",
              "minLength": 1,
              "description": "Plugin source (owner/repo, plugin@marketplace, market:plugin@marketplace, or URL)."
            },
            "name": {
              "type": "string",
              "description": "Optional explicit plugin name used for presence matching."
            },
            "installed": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the plugin is currently installed."
            }
          }
        }
        """;

    public override string ResourceType => CopilotPluginResource.ResourceType;

    public override string CommandName => "copilot-plugin";

    public override string Description => "Ensure a GitHub Copilot CLI plugin is installed.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Copilot", "Plugin"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static string ResolvePluginName(string source, string? explicitName)
    {
        if (!string.IsNullOrWhiteSpace(explicitName))
        {
            return explicitName.Trim();
        }

        string baseSource = source.Split('@', 2)[0];
        if (baseSource.StartsWith("market:", StringComparison.OrdinalIgnoreCase))
        {
            baseSource = baseSource["market:".Length..];
        }

        int lastSlash = baseSource.LastIndexOf('/');
        string candidate = lastSlash >= 0 ? baseSource[(lastSlash + 1)..] : baseSource;
        return string.IsNullOrWhiteSpace(candidate) ? source : candidate;
    }

    protected override async Task<CopilotPluginProperties> GetCoreAsync(
        CopilotPluginProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        string resolvedName = ResolvePluginName(desired.Source, desired.Name);

        string? copilot = DevToolsHostFactory.ResolveWithRefresh(processRunner, "copilot");
        if (copilot is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "copilot CLI was not found on PATH; reporting installed=false.", cancellationToken).ConfigureAwait(false);
            return new CopilotPluginProperties
            {
                Source = desired.Source,
                Name = resolvedName,
                Installed = false,
            };
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["plugin", "list"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"copilot plugin list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        bool installed = DscToolProcessRunner.ContainsWholeToken(combined, resolvedName, StringComparison.OrdinalIgnoreCase);
        return new CopilotPluginProperties
        {
            Source = desired.Source,
            Name = resolvedName,
            Installed = installed,
        };
    }

    protected override async Task<DscResourceTestResult<CopilotPluginProperties>> TestCoreAsync(
        CopilotPluginProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        CopilotPluginProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Installed == true;
        return new DscResourceTestResult<CopilotPluginProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["installed"]);
    }

    protected override async Task<DscResourceSetResult<CopilotPluginProperties>> SetCoreAsync(
        CopilotPluginProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        CopilotPluginProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);

        if (before.Installed == true)
        {
            return new DscResourceSetResult<CopilotPluginProperties>(before, before, []);
        }

        CopilotPluginProperties after = new()
        {
            Source = desired.Source,
            Name = before.Name,
            Installed = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<CopilotPluginProperties>(before, after, ["installed"]);
        }

        string copilot = DevToolsHostFactory.ResolveWithRefresh(processRunner, "copilot")
            ?? throw new InvalidOperationException("copilot CLI is not installed or not found on PATH.");

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["plugin", "install", desired.Source],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"copilot plugin install '{desired.Source}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        return new DscResourceSetResult<CopilotPluginProperties>(before, after, ["installed"]);
    }

    private static void ValidateInput(CopilotPluginProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Source))
        {
            throw new DscResourceInputException("Property 'source' is required and cannot be empty.");
        }
    }
}