using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed class UvToolHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<UvToolProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "UvTool",
          "type": "object",
          "additionalProperties": false,
          "required": ["name"],
          "properties": {
            "name": {
              "type": "string",
              "minLength": 1,
              "description": "Python CLI tool package name managed via uv tool install."
            },
            "installed": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the uv tool is currently installed."
            }
          }
        }
        """;

    public override string ResourceType => UvToolResource.ResourceType;

    public override string CommandName => "uv-tool";

    public override string Description => "Ensure a Python CLI tool is installed via uv tool.";

    public override IReadOnlyList<string> Tags => ["DevTools", "Python", "Uv"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    protected override async Task<UvToolProperties> GetCoreAsync(
        UvToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);

        string? uv = DevToolsHostFactory.ResolveWithRefresh(processRunner, "uv");
        if (uv is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "uv CLI was not found on PATH; reporting installed=false.", cancellationToken).ConfigureAwait(false);
            return new UvToolProperties
            {
                Name = desired.Name,
                Installed = false,
            };
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            uv,
            ["tool", "list"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        string combined = DevToolsHostFactory.CombineOutput(result);
        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"uv tool list failed (exit {result.ExitCode}): {combined.Trim()}");
        }

        bool installed = DscToolProcessRunner.ContainsWholeToken(combined, desired.Name, StringComparison.OrdinalIgnoreCase);
        return new UvToolProperties
        {
            Name = desired.Name,
            Installed = installed,
        };
    }

    protected override async Task<DscResourceTestResult<UvToolProperties>> TestCoreAsync(
        UvToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        UvToolProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool inDesiredState = actual.Installed == true;
        return new DscResourceTestResult<UvToolProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["installed"]);
    }

    protected override async Task<DscResourceSetResult<UvToolProperties>> SetCoreAsync(
        UvToolProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateInput(desired);
        UvToolProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);

        if (before.Installed == true)
        {
            return new DscResourceSetResult<UvToolProperties>(before, before, []);
        }

        UvToolProperties after = new()
        {
            Name = desired.Name,
            Installed = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<UvToolProperties>(before, after, ["installed"]);
        }

        string uv = DevToolsHostFactory.ResolveWithRefresh(processRunner, "uv")
            ?? throw new InvalidOperationException("uv CLI is not installed or not found on PATH.");

        DscToolProcessResult result = await processRunner.RunAsync(
            uv,
            ["tool", "install", desired.Name],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"uv tool install '{desired.Name}' failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        return new DscResourceSetResult<UvToolProperties>(before, after, ["installed"]);
    }

    private static void ValidateInput(UvToolProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Name))
        {
            throw new DscResourceInputException("Property 'name' is required and cannot be empty.");
        }
    }
}