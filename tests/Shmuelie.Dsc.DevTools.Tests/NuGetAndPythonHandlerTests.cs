using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;
using Shmuelie.Dsc.Tools.DevTools;

namespace Shmuelie.Dsc.DevTools.Tests;

public sealed class NuGetAndPythonHandlerTests
{
    private const string SampleNuGetOutput = """
        Registered Sources:
          1.  nuget.org [Enabled]
              https://api.nuget.org/v3/index.json
          2.  PrivateFeed [Disabled]
              https://pkgs.example.invalid/nuget/v3/index.json
        """;

    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public void NuGetSource_ParseDetailedOutput_ExtractsNamesUrlsAndStatus()
    {
        IReadOnlyList<NuGetSourceHandler.ParsedNuGetSource> parsed = NuGetSourceHandler.ParseDetailedOutput(SampleNuGetOutput);
        Assert.Equal(2, parsed.Count);
        Assert.Equal("nuget.org", parsed[0].Name);
        Assert.Equal("https://api.nuget.org/v3/index.json", parsed[0].Url);
        Assert.True(parsed[0].Enabled);
        Assert.Equal("PrivateFeed", parsed[1].Name);
        Assert.Equal("https://pkgs.example.invalid/nuget/v3/index.json", parsed[1].Url);
        Assert.False(parsed[1].Enabled);
    }

    [Fact]
    public async Task NuGetSource_MatchesByUrlPattern_AndEnablesDisabledSource()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("dotnet", "/usr/bin/dotnet")
            .EnqueueResult(0, SampleNuGetOutput)
            .EnqueueResult(0, "Package source with Name: PrivateFeed enabled successfully.\n");

        NuGetSourceHandler handler = new(runner);
        JsonElement input = ToElement(
            new NuGetSourceProperties
            {
                Name = "DifferentAlias",
                UrlPattern = @"pkgs\.example\.invalid",
                Enabled = true,
            },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties);

        DscSetResponse setResult = await handler.SetAsync(
            input,
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);

        Assert.Equal("PrivateFeed", setResult.AfterState.GetProperty("name").GetString());
        Assert.True(setResult.AfterState.GetProperty("enabled").GetBoolean());
        Assert.Equal(["enabled"], setResult.ChangedProperties);
        Assert.Equal(["nuget", "enable", "source", "PrivateFeed"], runner.Invocations[1].Arguments);
    }

    [Fact]
    public async Task NuGetSource_DisabledWhenAbsent_IsCompliantAndNoOps()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("dotnet", "/usr/bin/dotnet")
            .EnqueueResult(0, SampleNuGetOutput)
            .EnqueueResult(0, SampleNuGetOutput);

        NuGetSourceHandler handler = new(runner);
        JsonElement input = ToElement(
            new NuGetSourceProperties { Name = "MissingFeed", Enabled = false },
            ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties);

        DscTestResponse test = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(test.InDesiredState);
        Assert.Empty(test.DifferingProperties!);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(set.ChangedProperties!);
    }

    [Fact]
    public async Task NuGetSource_AddsMissingSource_AndValidatesRequiredSourceUrlAndRegex()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .WithCommand("dotnet", "/usr/bin/dotnet")
            .EnqueueResult(0, SampleNuGetOutput)
            .EnqueueResult(0, "Package source added.\n")
            .EnqueueResult(0, SampleNuGetOutput);

        NuGetSourceHandler handler = new(runner);

        await Assert.ThrowsAsync<DscResourceInputException>(
            () => handler.GetAsync(
                ToElement(
                    new NuGetSourceProperties { Name = "BadRegex", UrlPattern = "[unclosed" },
                    ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));

        DscSetResponse added = await handler.SetAsync(
            ToElement(
                new NuGetSourceProperties { Name = "MyFeed", Source = "https://example.org/v3/index.json" },
                ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties),
            CreateContext(handler.ResourceType),
            TestContext.Current.CancellationToken);
        Assert.True(added.AfterState.GetProperty("enabled").GetBoolean());
        Assert.Equal(["source", "enabled"], added.ChangedProperties);
        Assert.Equal(
            ["nuget", "add", "source", "https://example.org/v3/index.json", "--name", "MyFeed"],
            runner.Invocations[1].Arguments);

        await Assert.ThrowsAsync<DscResourceInputException>(
            () => handler.SetAsync(
                ToElement(
                    new NuGetSourceProperties { Name = "MissingWithoutUrl" },
                    ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));
    }
}