using System.Text;
using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;
using Shmuelie.Dsc.Tools.Windows;

namespace Shmuelie.Dsc.Windows.Tests;

public sealed class DevDriveHandlerTests
{
    private const long GiB = DevDriveHandler.GiB;
    private static readonly DevDriveProperties Desired = new() { DriveLetter = "d:" };

    private static DscResourceContext Context(List<string>? traces = null, bool whatIf = false) =>
        new(DevDriveResource.ResourceType, whatIf ? DscExecutionKind.WhatIf : DscExecutionKind.Actual,
            (_, message, _) => { traces?.Add(message); return Task.CompletedTask; },
            (_, _, _) => Task.CompletedTask);

    private static JsonElement Input(DevDriveProperties? desired = null) =>
        JsonSerializer.SerializeToElement(desired ?? Desired, ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveProperties);

    private static DevDriveHandler Handler(FakeDevDriveStore store) => new(new FakeWindowsPlatform(true), store);

    [Fact]
    public async Task CompliantDevDrive_GetTestSetAreNormalizedNoOps()
    {
        FakeDevDriveStore store = new() { Volume = new(50 * GiB, "ReFS", true, "Dev") };
        DevDriveHandler handler = Handler(store);
        JsonElement input = Input(Desired with { Label = "Dev", Exists = false, IsDevDrive = false, SizeGb = 1 });
        DscGetResponse get = await handler.GetAsync(input, Context(), TestContext.Current.CancellationToken);
        Assert.Equal("D", get.ActualState.GetProperty("driveLetter").GetString());
        Assert.True(get.ActualState.GetProperty("exists").GetBoolean());
        Assert.Equal(50, get.ActualState.GetProperty("sizeGb").GetInt64());
        Assert.True((await handler.TestAsync(input, Context(), TestContext.Current.CancellationToken)).InDesiredState);
        DscSetResponse set = await handler.SetAsync(input, Context(), TestContext.Current.CancellationToken);
        Assert.Empty(set.ChangedProperties!);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.DiskReads);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(60)]
    public async Task MissingPartition_UsesUnallocatedSpaceWithoutReadingSource_AndSecondSetIsNoOp(long sizeGb)
    {
        FakeDevDriveStore store = new() { Disk = new(1, 3, sizeGb * GiB + 1234) };
        DevDriveHandler handler = Handler(store);
        Assert.False((await handler.TestAsync(Input(), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        DscSetResponse set = await handler.SetAsync(Input(Desired with { Label = "Build" }), Context(), TestContext.Current.CancellationToken);
        Assert.Equal([$"create:3:D:{sizeGb * GiB}", "format:D:Build"], store.Actions);
        Assert.Equal(sizeGb, set.AfterState.GetProperty("sizeGb").GetInt64());
        Assert.True(set.AfterState.GetProperty("isDevDrive").GetBoolean());
        Assert.Equal(0, store.SourceReads);
        Assert.Empty((await handler.SetAsync(Input(Desired with { Label = "Build" }), Context(), TestContext.Current.CancellationToken)).ChangedProperties!);
        Assert.Equal(2, store.Actions.Count);
    }

    [Fact]
    public async Task MissingPartition_ShrinksHalfSourceFreeSpaceBeforeCreatingAndFormatting()
    {
        FakeDevDriveStore store = new() { Disk = new(1, 0, 20 * GiB), Source = new(0, 600 * GiB, 300 * GiB, 400 * GiB) };
        DscSetResponse set = await Handler(store).SetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(["resize:C:483183820800", "create:0:D:161061273600", "format:D:"], store.Actions);
        Assert.Equal(150, set.AfterState.GetProperty("sizeGb").GetInt64());
        Assert.Equal(150 * GiB, store.Source.FreeBytes);
    }

    [Fact]
    public async Task Shrink_IsConstrainedBySupportedMinimumAndPreservesExactSafetyMargin()
    {
        FakeDevDriveStore store = new() { Source = new(0, 600 * GiB, 150 * GiB, 550 * GiB) };
        await Handler(store).SetAsync(Input(), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(550 * GiB, store.Source.SizeBytes);
        Assert.Equal(100 * GiB, store.Source.FreeBytes);
        Assert.Equal(50 * GiB, store.Volume!.SizeBytes);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData("", 1)]
    [InlineData("RAW", 1)]
    [InlineData("RAW", 2)]
    public async Task ExistingUnformattedPartition_FormatsEvenOnMultipleDisks(string? fileSystem, int diskCount)
    {
        FakeDevDriveStore store = new() { Disk = new(diskCount, 0, 0), Volume = new(50 * GiB, fileSystem, false, null) };
        DscSetResponse set = await Handler(store).SetAsync(Input(Desired with { AutoShrinkSingleDisk = false }), Context(), TestContext.Current.CancellationToken);
        Assert.Equal(["format:D:"], store.Actions);
        Assert.Equal("ReFS", set.AfterState.GetProperty("fileSystem").GetString());
        Assert.Equal(0, store.DiskReads);
    }

    [Theory]
    [InlineData("NTFS", "get")]
    [InlineData("NTFS", "test")]
    [InlineData("NTFS", "set")]
    [InlineData("FAT32", "get")]
    [InlineData("FAT32", "test")]
    [InlineData("FAT32", "set")]
    [InlineData("ReFS", "get")]
    [InlineData("ReFS", "test")]
    [InlineData("ReFS", "set")]
    public async Task OccupiedFormattedNonDevDrive_RefusesAllOperations(string fileSystem, string operation)
    {
        FakeDevDriveStore store = new() { Volume = new(100 * GiB, fileSystem, false, "Data") };
        DscResourceHost host = WindowsHostFactory.Create(platform: new FakeWindowsPlatform(true), devDriveStore: store);
        StringWriter errors = new();
        int exit = await host.RunAsync(["dev-drive", operation], new StringReader(Input().GetRawText()),
            new StringWriter(), errors, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Error, exit);
        Assert.Contains("will never be reformatted", errors.ToString(), StringComparison.Ordinal);
        Assert.Contains("unused drive letter", errors.ToString(), StringComparison.Ordinal);
        Assert.Empty(store.Actions);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task MissingPartition_RejectsMultipleDisksOrDisabledAutomation(int diskCount, bool autoShrink)
    {
        FakeDevDriveStore store = new() { Disk = new(diskCount, 0, 100 * GiB) };
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(store).SetAsync(Input(Desired with { AutoShrinkSingleDisk = autoShrink }), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("Disk Management", error.Message, StringComparison.Ordinal);
        Assert.Empty(store.Actions);
        Assert.Equal(0, store.SourceReads);
    }

    [Theory]
    [InlineData(98, 200)]
    [InlineData(150, 100)]
    [InlineData(300, 49)]
    public async Task Shrink_RejectsInsufficientSpaceSafetyMarginOrSupportedMinimum(long freeGb, long shrinkCapacityGb)
    {
        FakeDevDriveStore store = new() { Source = new(0, 600 * GiB, freeGb * GiB, (600 - shrinkCapacityGb) * GiB) };
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(store).SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("Cannot safely shrink", error.Message, StringComparison.Ordinal);
        Assert.Empty(store.Actions);
    }

    [Fact]
    public async Task Shrink_RejectsSourceOnDifferentDisk()
    {
        FakeDevDriveStore store = new() { Source = new(4, 600 * GiB, 300 * GiB, 200 * GiB) };
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handler(store).SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Empty(store.Actions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingUndersizedPartition_IsNoncompliantAndNeverModified(bool isDevDrive)
    {
        FakeDevDriveStore store = new() { Volume = new(50 * GiB - 1, isDevDrive ? "ReFS" : "RAW", isDevDrive, null) };
        DevDriveHandler handler = Handler(store);
        Assert.False((await handler.TestAsync(Input(), Context(), TestContext.Current.CancellationToken)).InDesiredState);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.SetAsync(Input(), Context(), TestContext.Current.CancellationToken));
        Assert.Contains("Enlarge it manually", error.Message, StringComparison.Ordinal);
        Assert.Empty(store.Actions);
    }

    [Fact]
    public async Task LabelDrift_RenamesWithoutReformattingThenBecomesCompliant()
    {
        FakeDevDriveStore store = new() { Volume = new(100 * GiB, "ReFS", true, "Old") };
        DevDriveHandler handler = Handler(store);
        JsonElement input = Input(Desired with { Label = "New" });
        Assert.False((await handler.TestAsync(input, Context(), TestContext.Current.CancellationToken)).InDesiredState);
        DscSetResponse set = await handler.SetAsync(input, Context(), TestContext.Current.CancellationToken);
        Assert.Equal(["label:D:New"], store.Actions);
        Assert.Equal(["label"], set.ChangedProperties);
        Assert.True((await handler.TestAsync(input, Context(), TestContext.Current.CancellationToken)).InDesiredState);
        Assert.Empty((await handler.SetAsync(input, Context(), TestContext.Current.CancellationToken)).ChangedProperties!);
        Assert.Single(store.Actions);
    }

    [Theory]
    [InlineData("unallocated")]
    [InlineData("shrink")]
    [InlineData("raw")]
    [InlineData("label")]
    public async Task WhatIf_SimulatesAfterStateAndTracesActionsWithoutWrites(string scenario)
    {
        FakeDevDriveStore store = new() { Disk = new(1, 0, scenario == "unallocated" ? 60 * GiB : 0) };
        if (scenario is "raw" or "label")
        {
            store.Volume = new(60 * GiB, scenario == "raw" ? "RAW" : "ReFS", scenario == "label", "Old");
        }

        DevDriveVolumeInfo? before = store.Volume;
        List<string> traces = [];
        DscSetResponse result = await Handler(store).SetAsync(Input(Desired with { Label = "Dev" }),
            Context(traces, whatIf: true), TestContext.Current.CancellationToken);
        Assert.True(result.AfterState.GetProperty("exists").GetBoolean());
        Assert.True(result.AfterState.GetProperty("isDevDrive").GetBoolean());
        Assert.Equal("Dev", result.AfterState.GetProperty("label").GetString());
        Assert.True(result.AfterState.GetProperty("sizeGb").GetInt64() >= 50);
        Assert.Empty(store.Actions);
        Assert.Equal(before, store.Volume);
        Assert.Contains(traces, text => text.Contains(scenario == "label" ? "Set-Volume" : "Format-Volume", StringComparison.Ordinal));
        if (scenario == "shrink")
        {
            Assert.Contains(traces, text => text.Contains("Resize-Partition", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("""{"driveLetter":""}""")]
    [InlineData("""{"driveLetter":"DD"}""")]
    [InlineData("""{"driveLetter":"D::"}""")]
    [InlineData("""{"driveLetter":" D"}""")]
    [InlineData("""{"driveLetter":"é"}""")]
    [InlineData("""{"driveLetter":"D;whoami"}""")]
    [InlineData("""{"driveLetter":"D","sourceDriveLetter":"C;whoami"}""")]
    [InlineData("""{"driveLetter":"D","sourceDriveLetter":"d:"}""")]
    [InlineData("""{"driveLetter":"D","minimumSizeGb":49}""")]
    [InlineData("""{"driveLetter":"D","sourceMinFreeSpaceGb":-1}""")]
    [InlineData("""{"driveLetter":"D","label":"bad\nlabel"}""")]
    [InlineData("""{"driveLetter":"D","label":"bad|label"}""")]
    public async Task InvalidInput_IsRejectedBeforeStorageReads(string json)
    {
        FakeDevDriveStore store = new();
        using JsonDocument input = JsonDocument.Parse(json);
        await Assert.ThrowsAsync<DscResourceInputException>(() =>
            Handler(store).GetAsync(input.RootElement, Context(), TestContext.Current.CancellationToken));
        Assert.Equal(0, store.VolumeReads);
        Assert.Empty(store.Actions);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"driveLetter":null}""")]
    public async Task MissingOrNullRequiredDrive_IsRejectedByHost(string json)
    {
        FakeDevDriveStore store = new();
        DscResourceHost host = WindowsHostFactory.Create(platform: new FakeWindowsPlatform(true), devDriveStore: store);
        int exit = await host.RunAsync(["dev-drive", "get"], new StringReader(json), new StringWriter(),
            new StringWriter(), TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.InvalidInput, exit);
        Assert.Equal(0, store.VolumeReads);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("test")]
    [InlineData("set")]
    public async Task NonWindows_ReturnsUnsupportedBeforeStorageReads(string operation)
    {
        FakeDevDriveStore store = new();
        DscResourceHost host = WindowsHostFactory.Create(platform: new FakeWindowsPlatform(false), devDriveStore: store);
        StringWriter errors = new();
        int exit = await host.RunAsync(["dev-drive", operation], new StringReader(Input().GetRawText()),
            new StringWriter(), errors, TestContext.Current.CancellationToken);
        Assert.Equal(DscHostExitCodes.Unsupported, exit);
        Assert.Contains("Windows only", errors.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, store.VolumeReads);
    }

    [Theory]
    [InlineData("This is a trusted developer volume.", true)]
    [InlineData("This is an untrusted developer volume.\r\nFilters allowed: WdFilter", true)]
    [InlineData("This is not a developer volume.", false)]
    public void NativeQuery_RecognizesExplicitOptimizationState(string text, bool expected) =>
        Assert.Equal(expected, NativeDevDriveStore.ParseDevDriveQuery(text));

    [Fact]
    public void NativeQuery_DoesNotTreatSuccessfulButUnknownOutputAsDevDrive() =>
        Assert.Throws<InvalidOperationException>(() => NativeDevDriveStore.ParseDevDriveQuery("Dev Drive support is enabled."));

    [Theory]
    [InlineData(0, "This is a trusted developer volume.", true)]
    [InlineData(0, "This is not a developer volume.", false)]
    public async Task NativeStore_QueriesReFsUsingNormalizedDriveAndFsutil(int exit, string text, bool expected)
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, """{"sizeBytes":53687091200,"fileSystem":"ReFS","label":"Dev"}""")
            .EnqueueResult(exit, text);
        DevDriveVolumeInfo? volume = await new NativeDevDriveStore(runner).GetVolumeAsync("d:", TestContext.Current.CancellationToken);
        Assert.Equal(expected, volume!.IsDevDrive);
        Assert.Equal(["devdrv", "query", "D:"], runner.Invocations[1].Arguments);
    }

    [Fact]
    public async Task NativeStore_QueryElevationFailureIsNotMisreportedAsMissing()
    {
        FakeProcessRunner runner = new FakeProcessRunner()
            .EnqueueResult(0, """{"sizeBytes":53687091200,"fileSystem":"ReFS","label":"Dev"}""")
            .EnqueueResult(5, stderr: "Access is denied");
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new NativeDevDriveStore(runner).GetVolumeAsync("D", TestContext.Current.CancellationToken));
        Assert.Contains("Access is denied", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("null", false, null)]
    [InlineData("""{"sizeBytes":53687091200,"fileSystem":"RAW","label":""}""", true, "RAW")]
    [InlineData("""{"sizeBytes":53687091200,"fileSystem":"Unknown","label":""}""", true, "RAW")]
    [InlineData("""{"sizeBytes":53687091200,"fileSystem":"NTFS","label":"Data"}""", true, "NTFS")]
    public async Task NativeStore_DistinguishesMissingRawAndFormattedVolumesWithoutFsutil(string json, bool exists, string? fileSystem)
    {
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0, json);
        DevDriveVolumeInfo? volume = await new NativeDevDriveStore(runner).GetVolumeAsync("D", TestContext.Current.CancellationToken);
        Assert.Equal(exists, volume is not null);
        Assert.Equal(fileSystem, volume?.FileSystem);
        Assert.False(volume?.IsDevDrive ?? false);
        Assert.Single(runner.Invocations);
    }

    [Fact]
    public async Task NativeStore_PassesPotentialPowerShellLabelSyntaxOnlyAsEncodedData()
    {
        const string label = "Dev'; $(Write-Output injected)";
        FakeProcessRunner runner = new FakeProcessRunner().EnqueueResult(0);
        await new NativeDevDriveStore(runner).FormatAsync("d:", label, TestContext.Current.CancellationToken);
        string[] arguments = Assert.Single(runner.Invocations).Arguments;
        string script = Encoding.Unicode.GetString(Convert.FromBase64String(arguments[^1]));
        Assert.DoesNotContain(label, script, StringComparison.Ordinal);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(label)), script, StringComparison.Ordinal);
        Assert.Contains("Refusing to format", script, StringComparison.Ordinal);
        Assert.DoesNotContain("-Force", script, StringComparison.Ordinal);
    }
}

internal sealed class FakeDevDriveStore : IDevDriveStore
{
    public DevDriveVolumeInfo? Volume { get; set; }

    public DevDriveDiskInfo Disk { get; set; } = new(1, 0, 0);

    public DevDriveSourceInfo Source { get; set; } = new(0, 600 * DevDriveHandler.GiB, 300 * DevDriveHandler.GiB, 200 * DevDriveHandler.GiB);

    public List<string> Actions { get; } = [];

    public int VolumeReads { get; private set; }

    public int DiskReads { get; private set; }

    public int SourceReads { get; private set; }

    public Task<DevDriveVolumeInfo?> GetVolumeAsync(string driveLetter, CancellationToken cancellationToken)
    {
        VolumeReads++;
        return Task.FromResult(Volume);
    }

    public Task<DevDriveDiskInfo> GetDiskAsync(CancellationToken cancellationToken)
    {
        DiskReads++;
        return Task.FromResult(Disk);
    }

    public Task<DevDriveSourceInfo> GetSourceAsync(string driveLetter, CancellationToken cancellationToken)
    {
        SourceReads++;
        return Task.FromResult(Source);
    }

    public Task ResizeSourceAsync(string driveLetter, long sizeBytes, long minimumFreeSpaceBytes, CancellationToken cancellationToken)
    {
        Actions.Add($"resize:{driveLetter}:{sizeBytes}");
        Source = Source with { FreeBytes = Source.FreeBytes - (Source.SizeBytes - sizeBytes), SizeBytes = sizeBytes };
        return Task.CompletedTask;
    }

    public Task CreatePartitionAsync(int diskNumber, string driveLetter, long sizeBytes, CancellationToken cancellationToken)
    {
        Actions.Add($"create:{diskNumber}:{driveLetter}:{sizeBytes}");
        Volume = new(sizeBytes, "RAW", false, null);
        return Task.CompletedTask;
    }

    public Task FormatAsync(string driveLetter, string? label, CancellationToken cancellationToken)
    {
        Actions.Add($"format:{driveLetter}:{label}");
        Volume = Volume! with { FileSystem = "ReFS", IsDevDrive = true, Label = label };
        return Task.CompletedTask;
    }

    public Task SetLabelAsync(string driveLetter, string label, CancellationToken cancellationToken)
    {
        Actions.Add($"label:{driveLetter}:{label}");
        Volume = Volume! with { Label = label };
        return Task.CompletedTask;
    }
}