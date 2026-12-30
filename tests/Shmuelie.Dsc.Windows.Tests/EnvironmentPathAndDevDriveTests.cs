using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;
using Shmuelie.Dsc.Tools.Windows;

namespace Shmuelie.Dsc.Windows.Tests;

internal sealed class FakeEnvironmentPathStore : IEnvironmentPathStore
{
    public Dictionary<string, string> RawPaths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int BroadcastCount { get; private set; }

    public int ExpandWriteCount { get; private set; }

    public string? GetRawPath(string scope) =>
        RawPaths.TryGetValue(scope, out string? raw) ? raw : null;

    public void SetRawExpandPath(string scope, string rawPath)
    {
        ExpandWriteCount++;
        RawPaths[scope] = rawPath;
    }

    public void BroadcastEnvironmentChange()
    {
        BroadcastCount++;
    }
}

public sealed class EnvironmentPathAndDevDriveTests
{
    [Fact]
    public async Task EnvironmentPath_PreservesExpandSzTokens_AppendPrependCaseDedupeRemoveExportAndWhatIf()
    {
        FakeEnvironmentPathStore store = new();
        store.RawPaths["Machine"] = @"%SystemRoot%\system32;%SystemRoot%;C:\Tools\bin\";
        store.RawPaths["User"] = @"%LOCALAPPDATA%\Programs";

        DscResourceHost host = WindowsHostFactory.Create(
            platform: new FakeWindowsPlatform(true),
            environmentPathStore: store);

        // 1. Case + trailing-slash match on Machine PATH is already compliant
        string existingPayload = JsonSerializer.Serialize(
            new EnvironmentPathProperties { Entry = @"c:\tools\bin", Scope = "Machine" },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties);
        StringWriter testExistingOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "test"], new StringReader(existingPayload), testExistingOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal("[]", testExistingOut.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[1]);

        // 2. WhatIf prepend does not mutate store or broadcast
        string prependPayload = JsonSerializer.Serialize(
            new EnvironmentPathProperties { Entry = @"D:\MyTools\bin", Scope = "Machine", Position = "Prepend" },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "set", "--what-if"], new StringReader(prependPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(0, store.ExpandWriteCount);
        Assert.Equal(0, store.BroadcastCount);

        // 3. Actual Prepend preserves %SystemRoot% tokens unexpanded and broadcasts WM_SETTINGCHANGE
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "set"], new StringReader(prependPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(@"D:\MyTools\bin;%SystemRoot%\system32;%SystemRoot%;C:\Tools\bin\", store.RawPaths["Machine"]);
        Assert.Equal(1, store.ExpandWriteCount);
        Assert.Equal(1, store.BroadcastCount);

        // 4. Append to User scope preserves %LOCALAPPDATA%
        string appendUserPayload = JsonSerializer.Serialize(
            new EnvironmentPathProperties { Entry = @"%USERPROFILE%\.local\bin", Scope = "User", Position = "Append" },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "set"], new StringReader(appendUserPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(@"%LOCALAPPDATA%\Programs;%USERPROFILE%\.local\bin", store.RawPaths["User"]);

        // 5. Export enumerates entries from both scopes
        StringWriter exportOut = new();
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "export"], TextReader.Null, exportOut, new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Contains(@"%SystemRoot%\\system32", exportOut.ToString(), StringComparison.Ordinal);
        Assert.Contains(@"%LOCALAPPDATA%\\Programs", exportOut.ToString(), StringComparison.Ordinal);

        // 6. Remove via _exist: false removes only the target entry and preserves ordering
        string removePayload = JsonSerializer.Serialize(
            new EnvironmentPathProperties { Entry = @"C:\Tools\bin", Scope = "Machine", Exist = false },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["environment-path", "set"], new StringReader(removePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(@"D:\MyTools\bin;%SystemRoot%\system32;%SystemRoot%", store.RawPaths["Machine"]);
    }

    [Fact]
    public async Task DevDriveFilters_ParsesFsutil_HandlesMergeExactDedupeWhatIfAndElevationError()
    {
        const string sampleFsutilOutput = """
            This is a trusted developer volume.
            Developer volumes are protected by antivirus filter.
            Filters allowed on any developer volume:
                WdFilter, PrjFlt
            """;

        Assert.Equal(["WdFilter", "PrjFlt"], DevDriveFiltersHandler.ParseAllowedFilters(sampleFsutilOutput));
        Assert.Equal(["PrjFlt", "DfmFlt"], DevDriveFiltersHandler.ParseAllowedFilters("Filters allowed on any developer volume: PrjFlt, DfmFlt"));
        Assert.Empty(DevDriveFiltersHandler.ParseAllowedFilters("Filters allowed on any developer volume: <none>"));

        FakeProcessRunner runner = new FakeProcessRunner()
            // 1. Merge mode: PrjFlt already allowed, DfmFlt missing -> what-if
            .EnqueueResult(0, sampleFsutilOutput)
            // 2. Merge mode: actual set merges WdFilter + PrjFlt + DfmFlt (case-insensitive dedupe)
            .EnqueueResult(0, sampleFsutilOutput)
            .EnqueueResult(0, "Successfully set filters allowed.")
            // 3. Exact mode: WdFilter is extra -> set replaces with exact requested list
            .EnqueueResult(0, sampleFsutilOutput)
            .EnqueueResult(0, "Successfully set filters allowed.")
            // 4. Elevation error on query fails clearly
            .EnqueueResult(1, "", "Error 5: Access is denied.");

        DscResourceHost host = WindowsHostFactory.Create(
            platform: new FakeWindowsPlatform(true),
            processRunner: runner);

        string mergePayload = JsonSerializer.Serialize(
            new DevDriveFiltersProperties { DriveLetter = "D:", Filters = ["prjflt", "DfmFlt"], Mode = "Merge" },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties);

        // WhatIf should only query fsutil, never call setfiltersallowed
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dev-drive-filters", "set", "--what-if"], new StringReader(mergePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Single(runner.Invocations);
        Assert.Equal(["devdrv", "query", "D:"], runner.Invocations[0].Arguments);

        // Actual Merge set preserves WdFilter and deduplicates prjflt vs PrjFlt
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dev-drive-filters", "set"], new StringReader(mergePayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(["devdrv", "setfiltersallowed", "WdFilter, PrjFlt, DfmFlt"], runner.Invocations[^1].Arguments);

        // Exact mode drops WdFilter
        string exactPayload = JsonSerializer.Serialize(
            new DevDriveFiltersProperties { DriveLetter = "D", Filters = ["PrjFlt", "ProjFS"], Mode = "Exact" },
            ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersProperties);
        Assert.Equal(DscHostExitCodes.Success, await host.RunAsync(["dev-drive-filters", "set"], new StringReader(exactPayload), new StringWriter(), new StringWriter(), TestContext.Current.CancellationToken));
        Assert.Equal(["devdrv", "setfiltersallowed", "PrjFlt, ProjFS"], runner.Invocations[^1].Arguments);

        // Elevation error
        StringWriter errWriter = new();
        Assert.Equal(DscHostExitCodes.Error, await host.RunAsync(["dev-drive-filters", "get"], new StringReader(mergePayload), new StringWriter(), errWriter, TestContext.Current.CancellationToken));
        Assert.Contains("elevation", errWriter.ToString(), StringComparison.OrdinalIgnoreCase);

        // Model round-trip
        EnvironmentPathResource envModel = new() { Name = "ep", Properties = new EnvironmentPathProperties { Entry = @"C:\Tools", Scope = "Machine", Position = "Append", Exist = true } };
        DevDriveFiltersResource ddModel = new() { Name = "dd", Properties = new DevDriveFiltersProperties { DriveLetter = "D", Filters = ["PrjFlt"], Mode = "Merge", AllowedFilters = ["PrjFlt"] } };
        Assert.Equal(envModel, JsonSerializer.Deserialize(JsonSerializer.Serialize(envModel, ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.EnvironmentPathResource));
        Assert.Equal(ddModel, JsonSerializer.Deserialize(JsonSerializer.Serialize(ddModel, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersResource), ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveFiltersResource));
    }
}