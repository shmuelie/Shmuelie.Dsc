using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class CopilotMarketplaceHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<CopilotMarketplaceProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "CopilotMarketplace",
          "type": "object",
          "additionalProperties": false,
          "required": ["name", "repository"],
          "properties": {
            "name": {
              "type": "string",
              "minLength": 1,
              "description": "Marketplace name declared in its marketplace.json."
            },
            "repository": {
              "type": "string",
              "minLength": 1,
              "description": "Marketplace source (owner/repo, URL, or local path)."
            },
            "installed": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the marketplace is currently registered."
            }
          }
        }
        """;

    public override string ResourceType => CopilotMarketplaceResource.ResourceType;

    public override string CommandName => "copilot-marketplace";

    public override string Description => "Ensure a GitHub Copilot CLI plugin marketplace is registered.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Copilot", "Marketplace"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    protected override async Task<CopilotMarketplaceProperties> GetCoreAsync(
        CopilotMarketplaceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);

        string? copilot = DevToolsHostFactory.ResolveWithRefresh(processRunner, "copilot");
        if (copilot is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "copilot CLI was not found on PATH; reporting installed=false.", cancellationToken).ConfigureAwait(false);
            return new CopilotMarketplaceProperties
            {
                Name = desired.Name,
                Repository = desired.Repository,
                Installed = false,
            };
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["plugin", "marketplace", "list"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"copilot plugin marketplace list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        bool installed = DscToolProcessRunner.ContainsWholeToken(combined, desired.Name, StringComparison.OrdinalIgnoreCase);
        return new CopilotMarketplaceProperties
        {
            Name = desired.Name,
            Repository = desired.Repository,
            Installed = installed,
        };
    }

    protected override async Task<DscResourceTestResult<CopilotMarketplaceProperties>> TestCoreAsync(
        CopilotMarketplaceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        CopilotMarketplaceProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Installed == true;
        return new DscResourceTestResult<CopilotMarketplaceProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["installed"]);
    }

    protected override async Task<DscResourceSetResult<CopilotMarketplaceProperties>> SetCoreAsync(
        CopilotMarketplaceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        CopilotMarketplaceProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);

        if (before.Installed == true)
        {
            return new DscResourceSetResult<CopilotMarketplaceProperties>(before, before, []);
        }

        CopilotMarketplaceProperties after = new()
        {
            Name = desired.Name,
            Repository = desired.Repository,
            Installed = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<CopilotMarketplaceProperties>(before, after, ["installed"]);
        }

        string copilot = DevToolsHostFactory.ResolveWithRefresh(processRunner, "copilot")
            ?? throw new InvalidOperationException("copilot CLI is not installed or not found on PATH.");

        DscToolProcessResult result = await processRunner.RunAsync(
            copilot,
            ["plugin", "marketplace", "add", desired.Repository],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"copilot plugin marketplace add '{desired.Repository}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        return new DscResourceSetResult<CopilotMarketplaceProperties>(before, after, ["installed"]);
    }

    private static void ValidateInput(CopilotMarketplaceProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Name))
        {
            throw new DscResourceInputException("Property 'name' is required and cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(desired.Repository))
        {
            throw new DscResourceInputException("Property 'repository' is required and cannot be empty.");
        }
    }
}