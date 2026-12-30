using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class CopilotConfigHandlerTests
{
    [Fact]
    public void BooleanNormalizationAndSecretFiltering_WorkAsExpected()
    {
        Assert.Equal("true", CopilotConfigHandler.NormalizeComparableValue("on"));
        Assert.Equal("true", CopilotConfigHandler.NormalizeComparableValue("TRUE"));
        Assert.Equal("false", CopilotConfigHandler.NormalizeComparableValue("off"));
        Assert.Equal("false", CopilotConfigHandler.NormalizeComparableValue("False"));
        Assert.Equal("dark", CopilotConfigHandler.NormalizeComparableValue("dark"));

        string json = """
            {
              "theme": "dark",
              "dynamicRetrieval": { "skills": true },
              "footer": { "showQuota": false },
              "auth": { "token": "gho_secret" },
              "apiKey": "do-not-export"
            }
            """;
        IReadOnlyList<(string Key, string Value)> parsed = CopilotConfigHandler.ParseConfigListJson(json);
        Assert.Contains(("theme", "dark"), parsed);
        Assert.Contains(("dynamicRetrieval.skills", "true"), parsed);
        Assert.Contains(("footer.showQuota", "false"), parsed);
        Assert.DoesNotContain(parsed, e => e.Key.Contains("token", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(parsed, e => e.Key.Contains("apiKey", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetTestSetDeleteExport_NestedKeysBooleanAliasesDashValueWhatIf()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("copilot", "/usr/bin/copilot")
            // 1. Test boolean normalization: actual "true" matches desired "on"
            .EnqueueResult(0, "true\n")
            // 2. WhatIf set for unset key (exit code 1)
            .EnqueueResult(1, "", "Key not set")
            // 3. Actual set with dash-prefixed value -> uses "--" separator
            .EnqueueResult(1, "", "Key not set")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "--custom-flag\n")
            // 4. Delete invokes --rm
            .EnqueueResult(0, "--custom-flag\n")
            .EnqueueResult(0, "")
            // 5. Export reads --list --json
            .EnqueueResult(0, """{"theme":"dark","dynamicRetrieval":{"skills":true}}""");

        DscResourceHost host = DevToolsHostFactory.Create(runner);

        // Boolean alias match
        string boolPayload = JsonSerializer.Serialize(
            new CopilotConfigProperties { Key = "dynamicRetrieval.skills", Value = "on" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigProperties);
        StringWriter boolOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "test"], new StringReader(boolPayload), boolOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", boolOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // Dash-prefixed value: what-if then actual set
        string dashPayload = JsonSerializer.Serialize(
            new CopilotConfigProperties { Key = "custom.arg", Value = "--custom-flag" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigProperties);
        int countBeforeWhatIf = runner.Invocations.Count;
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "set", "--what-if"], new StringReader(dashPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(countBeforeWhatIf + 1, runner.Invocations.Count);

        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "set"], new StringReader(dashPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["config", "custom.arg", "--", "--custom-flag"]));

        // Delete
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "delete"], new StringReader(dashPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(runner.Invocations, inv => inv.Arguments.SequenceEqual(["config", "--rm", "custom.arg"]));

        // Export
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("dynamicRetrieval.skills", exportOut.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"theme\"", exportOut.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingCopilot_GetReportsAbsent_SetFailsClosed()
    {
        FakeProcessRunner runner = new();
        DscResourceHost host = DevToolsHostFactory.Create(runner);
        string payload = JsonSerializer.Serialize(
            new CopilotConfigProperties { Key = "theme", Value = "dark" },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.CopilotConfigProperties);

        StringWriter getOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["copilot-config", "get"], new StringReader(payload), getOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains("\"_exist\":false", getOut.ToString(), StringComparison.Ordinal);

        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["copilot-config", "set"], new StringReader(payload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
    }
}