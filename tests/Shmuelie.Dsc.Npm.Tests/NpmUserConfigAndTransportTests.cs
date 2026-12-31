using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Npm;
using Shmuelie.Dsc.Tools.Npm;

namespace Shmuelie.Dsc.Npm.Tests;

public sealed class NpmUserConfigAndTransportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "shmuelie-dsc-npm-tests-" + Guid.NewGuid().ToString("N"));

    public NpmUserConfigAndTransportTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static DscResourceContext CreateContext(string resourceType, bool whatIf = false) =>
        new(
            resourceType,
            whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, _, _) => Task.CompletedTask,
            (_, _, _) => Task.CompletedTask);

    private static JsonElement ToElement<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.SerializeToElement(value, typeInfo);

    [Fact]
    public async Task ManifestPrint_EmitsAllThreeNpmResources()
    {
        DscResourceHost host = NpmHostFactory.Create(new FakeProcessRunner());
        StringWriter stdout = new();

        int exitCode = await host.RunAsync(["manifest", "print"], TextReader.Null, stdout, new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Success, exitCode);

        DscResourceManifestList? list = JsonSerializer.Deserialize(stdout.ToString(), DscJsonSerializerContext.Default.DscResourceManifestList);
        Assert.NotNull(list);
        Assert.Equal(3, list.Resources.Count);
        Assert.All(list.Resources, manifest => Assert.StartsWith("Shmuelie.Dsc.Npm/", manifest.Type, StringComparison.Ordinal));
    }

    [Fact]
    public async Task NpmUserConfig_CreatesUpdatesPreservesUnrelatedLines_AndRejectsDirectory()
    {
        string npmrc = Path.Combine(_root, ".npmrc");
        File.WriteAllText(npmrc, "save-exact=true\r\nregistry=https://old.invalid/\r\n");

        NpmUserConfigHandler handler = new();
        JsonElement input = ToElement(
            new NpmUserConfigProperties
            {
                Path = npmrc,
                Registry = "https://registry.npmjs.org/",
                AuthLines =
                [
                    "  @contoso:registry=https://pkgs.example.invalid/npm/registry/  ",
                    "//pkgs.example.invalid/npm/registry/:_authToken=${NPM_TOKEN}",
                    "@contoso:registry=https://pkgs.example.invalid/npm/registry/",
                ],
            },
            ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigProperties);

        DscTestResponse before = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.False(before.InDesiredState);

        DscSetResponse set = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(set.AfterState.GetProperty("inSync").GetBoolean());
        Assert.Equal(["inSync"], set.ChangedProperties);

        string updated = File.ReadAllText(npmrc);
        Assert.Contains("save-exact=true\r\n", updated);
        Assert.Contains("registry=https://registry.npmjs.org/\r\n", updated);
        Assert.Contains("@contoso:registry=https://pkgs.example.invalid/npm/registry/\r\n", updated);
        Assert.Contains("//pkgs.example.invalid/npm/registry/:_authToken=${NPM_TOKEN}\r\n", updated);

        DscTestResponse after = await handler.TestAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.True(after.InDesiredState);

        DscSetResponse idempotent = await handler.SetAsync(input, CreateContext(handler.ResourceType), TestContext.Current.CancellationToken);
        Assert.Empty(idempotent.ChangedProperties!);

        string dirPath = Path.Combine(_root, "not-a-file");
        Directory.CreateDirectory(dirPath);
        await Assert.ThrowsAsync<IOException>(
            () => handler.SetAsync(
                ToElement(
                    new NpmUserConfigProperties { Path = dirPath, Registry = "https://registry.npmjs.org/" },
                    ShmuelieNpmResourcesJsonSerializerContext.Default.NpmUserConfigProperties),
                CreateContext(handler.ResourceType),
                TestContext.Current.CancellationToken));
    }
}