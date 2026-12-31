using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Copilot;
using Shmuelie.Dsc.Tools.Copilot;

namespace Shmuelie.Dsc.Copilot.Tests;

public sealed class CopilotPluginAndMarketplaceHandlerTests
{
    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public async Task ManifestPrint_EmitsAllThreeCopilotResources()
    {
        DscResourceHost host = CopilotHostFactory.Create(new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(stdout.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(3, list.Resources.Count);
        Assert.All(list.Resources, manifest => Assert.StartsWith("Shmuelie.Dsc.Copilot/", manifest.Type, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("shmuelie/my-plugin", null, "my-plugin")]
    [InlineData("plugin-a@my-market", null, "plugin-a")]
    [InlineData("market:plugin-b@my-market", null, "plugin-b")]
    [InlineData("shmuelie/my-plugin", "explicit-name", "explicit-name")]
    public void CopilotPlugin_ResolvePluginName_MatchesExpected(string source, string? explicitName, string expected)
    {
        Assert.Equal(expected, CopilotPluginHandler.ResolvePluginName(source, explicitName));
    }

    [Fact]
    public async Task CopilotPlugin_MissingCli_GetReportsNotInstalled_SetThrows()
    {
        FakeProcessRunner runner = new();
        CopilotPluginHandler handler = new(runner);
        JsonElement input = ToElement(
            new CopilotPluginProperties { Source = "shmuelie/demo-plugin" },
            ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties);

        DscGetResponse get = await handler.GetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(get.ActualState.GetProperty("installed").GetBoolean());
        Assert.Equal("demo-plugin", get.ActualState.GetProperty("name").GetString());
        Assert.True(runner.RefreshCount > 0);

        DscTestResponse test = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(test.InDesiredState);
        Assert.Contains("installed", test.DifferingProperties!);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CopilotPlugin_SubstringTrapAndAnsi_RequiresWholeTokenMatch()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("copilot", "/usr/bin/copilot")
            .EnqueueResult(0, "\u001b[32mdemo-plugin-extra\u001b[0m  1.0.0\n")
            .EnqueueResult(0, "\u001b[32mdemo-plugin\u001b[0m  1.0.0\n");

        CopilotPluginHandler handler = new(runner);
        JsonElement input = ToElement(
            new CopilotPluginProperties { Source = "shmuelie/demo-plugin" },
            ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties);

        DscGetResponse first = await handler.GetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(first.ActualState.GetProperty("installed").GetBoolean());

        DscGetResponse second = await handler.GetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(second.ActualState.GetProperty("installed").GetBoolean());
    }

    [Fact]
    public async Task CopilotPlugin_SetInstallsWhenAbsent_AndNoOpsWhenPresent()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("copilot", "/usr/bin/copilot")
            .EnqueueResult(0, "No plugins installed\n")
            .EnqueueResult(0, "Installed successfully\n")
            .EnqueueResult(0, "demo-plugin 1.0.0\n");

        CopilotPluginHandler handler = new(runner);
        JsonElement input = ToElement(
            new CopilotPluginProperties { Source = "market:demo-plugin@shmuelie" },
            ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties);

        DscSetResponse first = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(first.BeforeState.GetProperty("installed").GetBoolean());
        Assert.True(first.AfterState.GetProperty("installed").GetBoolean());
        Assert.Equal(["installed"], first.ChangedProperties);
        Assert.Equal(["plugin", "install", "market:demo-plugin@shmuelie"], runner.Invocations[1].Arguments);

        DscSetResponse second = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(second.AfterState.GetProperty("installed").GetBoolean());
        Assert.Empty(second.ChangedProperties!);
        Assert.Equal(3, runner.Invocations.Count);
    }

    [Fact]
    public async Task CopilotPlugin_ListNonZeroExit_FailsClosed()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("copilot", "/usr/bin/copilot")
            .EnqueueResult(1, stderr: "auth error");

        CopilotPluginHandler handler = new(runner);
        JsonElement input = ToElement(
            new CopilotPluginProperties { Source = "shmuelie/demo" },
            ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotPluginProperties);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.GetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CopilotMarketplace_WhatIfAndSet_BehavesAsExpected()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("copilot", "/usr/bin/copilot")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "")
            .EnqueueResult(0, "Added marketplace\n");

        CopilotMarketplaceHandler handler = new(runner);
        JsonElement input = ToElement(
            new CopilotMarketplaceProperties { Name = "shmuelie-skills", Repository = "shmuelie/shmuelie-skills" },
            ShmuelieCopilotResourcesJsonSerializerContext.Default.CopilotMarketplaceProperties);

        DscSetResponse dryRun = await handler.SetAsync(
            input,
            CreateContext(handler.ResourceType, whatIf: true),
            TestContext.Current.CancellationToken);
        Assert.True(dryRun.AfterState.GetProperty("installed").GetBoolean());
        Assert.Equal(["installed"], dryRun.ChangedProperties);
        Assert.Single(runner.Invocations);

        DscSetResponse applied = await handler.SetAsync(
            input,
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);
        Assert.True(applied.AfterState.GetProperty("installed").GetBoolean());
        Assert.Equal(["plugin", "marketplace", "add", "shmuelie/shmuelie-skills"], runner.Invocations[2].Arguments);
    }
}
