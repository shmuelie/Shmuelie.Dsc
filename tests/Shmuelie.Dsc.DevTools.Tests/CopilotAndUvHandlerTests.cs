using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class CopilotAndUvHandlerTests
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
    public async Task UvTool_GetTestSet_CoversAbsentAndPresent()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("uv", "/usr/bin/uv")
            .EnqueueResult(0, "ruff v0.8.0\n")
            .EnqueueResult(0, "ruff v0.8.0\n")
            .EnqueueResult(0, "Installed httpie\n");

        UvToolHandler handler = new(runner);

        DscTestResponse present = await handler.TestAsync(
            ToElement(new UvToolProperties { Name = "ruff" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties),
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);
        Assert.True(present.InDesiredState);
        Assert.Empty(present.DifferingProperties!);

        DscSetResponse installed = await handler.SetAsync(
            ToElement(new UvToolProperties { Name = "httpie" }, ShmuelieDevToolsResourcesJsonSerializerContext.Default.UvToolProperties),
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);
        Assert.True(installed.AfterState.GetProperty("installed").GetBoolean());
        Assert.Equal(["installed"], installed.ChangedProperties);
        Assert.Equal(["tool", "install", "httpie"], runner.Invocations[2].Arguments);
    }
}