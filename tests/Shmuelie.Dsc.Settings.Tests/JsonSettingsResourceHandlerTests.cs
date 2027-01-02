using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Settings.Tests;

public sealed class JsonSettingsResourceHandlerTests
{
    [Fact]
    public async Task NestedSectionAndRoutingOverridesPreserveSiblingSections()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(JsonNode.Parse("""{"application":{"theme":"dark","unmanaged":true},"sibling":{"keep":42}}""")!.AsObject(),
            TestContext.Current.CancellationToken);
        SectionSettingsHandler handler = new(store);
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":"light","path":"route"}"""),
            TestInputs.Context(), TestContext.Current.CancellationToken);
        JsonObject actual = store.Read(TestContext.Current.CancellationToken);
        Assert.Equal("light", actual["application"]!["theme"]!.GetValue<string>());
        Assert.True(actual["application"]!["unmanaged"]!.GetValue<bool>());
        Assert.Equal(42, actual["sibling"]!["keep"]!.GetValue<int>());
        Assert.False(actual["application"]!.AsObject().ContainsKey("path"));
        Assert.Equal("route", response.AfterState.GetProperty("path").GetString());
        Assert.Equal(["theme"], response.ChangedProperties);
    }

    [Theory]
    [InlineData(DscExecutionKind.Actual)]
    [InlineData(DscExecutionKind.WhatIf)]
    public async Task ValidationRejectsCandidatesWithoutChangingFile(DscExecutionKind kind)
    {
        using SettingsDirectory directory = new();
        string original = """{"application":{"count":1}}""";
        File.WriteAllText(directory.FilePath, original);
        SectionSettingsHandler handler = new(new JsonSettingsFileStore(directory.FilePath));
        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.SetAsync(TestInputs.Input("""{"count":-1}"""), TestInputs.Context(kind), TestContext.Current.CancellationToken));
        Assert.Equal(original, File.ReadAllText(directory.FilePath));
    }

    [Fact]
    public async Task CompliantSetDoesNotRewriteFile()
    {
        using SettingsDirectory directory = new();
        string original = """{ "theme": "dark", "unmanaged": true }""";
        File.WriteAllText(directory.FilePath, original);
        SettingsHandler handler = new(new JsonSettingsFileStore(directory.FilePath, new() { WriteIndented = true }));
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":"dark"}"""),
            TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.Empty(response.ChangedProperties!);
        Assert.Equal(original, File.ReadAllText(directory.FilePath));
    }

    [Fact]
    public async Task SetOnlyPatchesRawSuppliedKeysAndPreservesUnmanagedSettings()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(JsonNode.Parse("""{"theme":"dark","count":8,"unmanaged":true}""")!.AsObject(), TestContext.Current.CancellationToken);
        IDscResourceHandler handler = new SettingsHandler(store);
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":"light"}"""), TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.Equal(["theme"], response.ChangedProperties);
        Assert.Equal("dark", response.BeforeState.GetProperty("theme").GetString());
        Assert.Equal("light", response.AfterState.GetProperty("theme").GetString());
        Assert.Equal(8, store.Read(TestContext.Current.CancellationToken)["count"]!.GetValue<int>());
        Assert.True(store.Read(TestContext.Current.CancellationToken)["unmanaged"]!.GetValue<bool>());
        Assert.Equal(SettingsProperties.JsonSchema, handler.JsonSchemaText);
        Assert.True(handler.Capabilities.HasFlag(DscResourceCapabilities.WhatIf));
    }

    [Fact]
    public async Task ExplicitNullAndZeroArePersistedDespiteSerializerIgnoreConditions()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(JsonNode.Parse("""{"theme":"dark","count":8}""")!.AsObject(), TestContext.Current.CancellationToken);
        SettingsHandler handler = new(store);
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":null,"count":0}"""), TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.Equal(["count", "theme"], response.ChangedProperties);
        JsonObject actual = store.Read(TestContext.Current.CancellationToken);
        Assert.True(actual.ContainsKey("theme"));
        Assert.Null(actual["theme"]);
        Assert.Equal(0, actual["count"]!.GetValue<int>());
    }

    [Fact]
    public async Task WhatIfReturnsPredictedStateWithoutChangingExistingFile()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(JsonNode.Parse("""{"theme":"dark","count":8}""")!.AsObject(), TestContext.Current.CancellationToken);
        string original = File.ReadAllText(directory.FilePath);
        SettingsHandler handler = new(store);
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":"light"}"""), TestInputs.Context(DscExecutionKind.WhatIf), TestContext.Current.CancellationToken);
        Assert.Equal(["theme"], response.ChangedProperties);
        Assert.Equal("light", response.AfterState.GetProperty("theme").GetString());
        Assert.Equal(original, File.ReadAllText(directory.FilePath));
    }

    [Fact]
    public async Task WhatIfAndGetDoNotCreateMissingSettingsFile()
    {
        using SettingsDirectory directory = new();
        SettingsHandler handler = new(new JsonSettingsFileStore(directory.FilePath));
        await handler.GetAsync(TestInputs.Input("{}"), TestInputs.Context(), TestContext.Current.CancellationToken);
        DscSetResponse response = await handler.SetAsync(TestInputs.Input("""{"theme":"light"}"""), TestInputs.Context(DscExecutionKind.WhatIf), TestContext.Current.CancellationToken);
        Assert.Equal("light", response.AfterState.GetProperty("theme").GetString());
        Assert.False(File.Exists(directory.FilePath));
    }

    [Fact]
    public async Task GetAndTestUseCurrentProjectionAndOnlyCompareSuppliedProperties()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        store.Write(JsonNode.Parse("""{"theme":"dark","count":8,"unmanaged":true}""")!.AsObject(), TestContext.Current.CancellationToken);
        SettingsHandler handler = new(store);
        DscGetResponse get = await handler.GetAsync(TestInputs.Input("{}"), TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.Equal("dark", get.ActualState.GetProperty("theme").GetString());
        Assert.False(get.ActualState.TryGetProperty("unmanaged", out _));
        DscTestResponse same = await handler.TestAsync(TestInputs.Input("""{"theme":"dark"}"""), TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.True(same.InDesiredState);
        Assert.Empty(same.DifferingProperties!);
        DscTestResponse different = await handler.TestAsync(TestInputs.Input("""{"theme":null}"""), TestInputs.Context(), TestContext.Current.CancellationToken);
        Assert.False(different.InDesiredState);
        Assert.Equal(["theme"], different.DifferingProperties);
    }

    [Fact]
    public async Task ConcurrentPartialSetsKeepOperationLocalSuppliedNames()
    {
        using SettingsDirectory directory = new();
        JsonSettingsFileStore store = new(directory.FilePath);
        SettingsHandler handler = new(store);
        await Task.WhenAll(
            handler.SetAsync(TestInputs.Input("""{"theme":"light"}"""), TestInputs.Context(), TestContext.Current.CancellationToken),
            handler.SetAsync(TestInputs.Input("""{"count":7}"""), TestInputs.Context(), TestContext.Current.CancellationToken));
        JsonObject actual = store.Read(TestContext.Current.CancellationToken);
        Assert.Equal("light", actual["theme"]!.GetValue<string>());
        Assert.Equal(7, actual["count"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"count":"bad"}""")]
    public async Task InvalidResourceInputIsReportedAsDscInputError(string input)
    {
        using SettingsDirectory directory = new();
        SettingsHandler handler = new(new JsonSettingsFileStore(directory.FilePath));
        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            handler.SetAsync(TestInputs.Input(input), TestInputs.Context(), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(directory.FilePath));
    }
}