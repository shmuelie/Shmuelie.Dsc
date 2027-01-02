using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class DevDriveHandler(IWindowsPlatform platform, IDevDriveStore store)
    : DscSchemaResourceHandlerBase<DevDriveProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.DevDriveProperties)
{
    internal const long GiB = 1024L * 1024 * 1024;

    public override string ResourceType => DevDriveResource.ResourceType;

    public override string CommandName => "dev-drive";

    public override string Description => "Provision a ReFS Dev Drive without reformatting existing formatted volumes.";

    public override IReadOnlyList<string> Tags => ["Windows", "DevDrive", "Filesystem"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    protected override async Task<DevDriveProperties> GetCoreAsync(
        DevDriveProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        DevDriveProperties normalized = ValidateInput(desired);
        DevDriveVolumeInfo? volume = await store.GetVolumeAsync(normalized.DriveLetter, cancellationToken).ConfigureAwait(false);
        EnsureSafeVolume(normalized.DriveLetter, volume);
        return CreateState(normalized, volume);
    }

    protected override async Task<DscResourceTestResult<DevDriveProperties>> TestCoreAsync(
        DevDriveProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        DevDriveProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        List<string> differences = GetDifferences(ValidateInput(desired), actual);
        return new(actual, differences.Count == 0, differences);
    }

    protected override async Task<DscResourceSetResult<DevDriveProperties>> SetCoreAsync(
        DevDriveProperties desired, DscResourceContext context, CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        DevDriveProperties normalized = ValidateInput(desired);
        DevDriveProperties before = await GetCoreAsync(normalized, context, cancellationToken).ConfigureAwait(false);
        List<string> differences = GetDifferences(normalized, before);
        if (differences.Count == 0)
        {
            return new(before, before, []);
        }

        bool whatIf = context.ExecutionType == DscExecutionKind.WhatIf;
        if (before.Exists == true && before.SizeGb < normalized.MinimumSizeGb)
        {
            throw new InvalidOperationException(
                $"Partition {normalized.DriveLetter}: is smaller than minimumSizeGb ({normalized.MinimumSizeGb}). Enlarge it manually; existing partitions are never resized or reformatted by this resource.");
        }

        long sizeBytes = (before.SizeGb ?? 0) * GiB;
        if (before.Exists != true)
        {
            DevDriveDiskInfo disk = await store.GetDiskAsync(cancellationToken).ConfigureAwait(false);
            if (disk.DiskCount != 1 || normalized.AutoShrinkSingleDisk != true)
            {
                throw new InvalidOperationException(
                    $"Cannot create {normalized.DriveLetter}: automatically (diskCount={disk.DiskCount}, autoShrinkSingleDisk={normalized.AutoShrinkSingleDisk}). Create an unformatted partition of at least {normalized.MinimumSizeGb} GiB at this drive letter using Disk Management, then run set again.");
            }

            sizeBytes = disk.LargestFreeExtentBytes / GiB * GiB;
            if (sizeBytes < normalized.MinimumSizeGb * GiB)
            {
                DevDriveSourceInfo source = await store.GetSourceAsync(normalized.SourceDriveLetter!, cancellationToken).ConfigureAwait(false);
                if (source.DiskNumber != disk.DiskNumber || source.SizeBytes < source.MinimumSizeBytes || source.FreeBytes < 0)
                {
                    throw new InvalidOperationException("The source partition cannot safely be shrunk on the single target disk. Create an unformatted target partition manually.");
                }

                // Do not combine separate unallocated extents: only the new contiguous shrink extent is guaranteed.
                sizeBytes = Math.Min(source.FreeBytes / 2, source.SizeBytes - source.MinimumSizeBytes) / GiB * GiB;
                if (sizeBytes < normalized.MinimumSizeGb * GiB
                    || source.FreeBytes - sizeBytes < normalized.SourceMinFreeSpaceGb * GiB)
                {
                    throw new InvalidOperationException(
                        $"Cannot safely shrink {normalized.SourceDriveLetter}: to create {normalized.DriveLetter}:. Half the free space, constrained by the supported partition minimum, must provide at least {normalized.MinimumSizeGb} GiB while preserving sourceMinFreeSpaceGb ({normalized.SourceMinFreeSpaceGb} GiB). Free more space or create the target partition manually.");
                }

                long sourceSize = source.SizeBytes - sizeBytes;
                await context.TraceAsync(DscMessageLevel.Information,
                    $"Resize-Partition {normalized.SourceDriveLetter}: to {sourceSize} bytes, preserving at least {normalized.SourceMinFreeSpaceGb} GiB free.",
                    cancellationToken).ConfigureAwait(false);
                if (!whatIf)
                {
                    await store.ResizeSourceAsync(normalized.SourceDriveLetter!, sourceSize, normalized.SourceMinFreeSpaceGb!.Value * GiB, cancellationToken).ConfigureAwait(false);
                }
            }

            await context.TraceAsync(DscMessageLevel.Information,
                $"New-Partition on disk {disk.DiskNumber} at {normalized.DriveLetter}: with {sizeBytes} bytes.",
                cancellationToken).ConfigureAwait(false);
            if (!whatIf)
            {
                await store.CreatePartitionAsync(disk.DiskNumber, normalized.DriveLetter, sizeBytes, cancellationToken).ConfigureAwait(false);
            }
        }

        if (before.IsDevDrive != true)
        {
            await context.TraceAsync(DscMessageLevel.Information,
                $"Format-Volume {normalized.DriveLetter}: as ReFS with -DevDrive.", cancellationToken).ConfigureAwait(false);
            if (!whatIf)
            {
                await store.FormatAsync(normalized.DriveLetter, normalized.Label, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (normalized.Label is not null && !StringComparer.Ordinal.Equals(normalized.Label, before.Label))
        {
            await context.TraceAsync(DscMessageLevel.Information,
                $"Set-Volume label on {normalized.DriveLetter}: without reformatting.", cancellationToken).ConfigureAwait(false);
            if (!whatIf)
            {
                await store.SetLabelAsync(normalized.DriveLetter, normalized.Label, cancellationToken).ConfigureAwait(false);
            }
        }

        DevDriveProperties after = whatIf
            ? normalized with { Exists = true, IsDevDrive = true, FileSystem = "ReFS", SizeGb = sizeBytes / GiB, Label = normalized.Label ?? before.Label }
            : await GetCoreAsync(normalized, context, cancellationToken).ConfigureAwait(false);
        if (GetDifferences(normalized, after).Count != 0)
        {
            throw new InvalidOperationException("Dev Drive provisioning did not reach the requested state. Inspect the partition in Disk Management before retrying.");
        }

        return new(before, after, differences);
    }

    internal static string NormalizeDriveLetter(string? value, string propertyName)
    {
        if (value is null || (value.Length != 1 && (value.Length != 2 || value[1] != ':')) || !char.IsAsciiLetter(value[0]))
        {
            throw new DscResourceInputException($"Parameter '{propertyName}' must be a single ASCII drive letter, optionally followed by a colon (for example 'D' or 'D:').");
        }

        return char.ToUpperInvariant(value[0]).ToString();
    }

    internal static void ValidateLabel(string? label)
    {
        if (label is not null && (label.Length > 32 || label.Any(char.IsControl) || label.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) >= 0))
        {
            throw new DscResourceInputException("Parameter 'label' must be a valid volume label of at most 32 characters without control characters or \\ / : * ? \" < > |.");
        }
    }

    private static DevDriveProperties ValidateInput(DevDriveProperties desired)
    {
        string drive = NormalizeDriveLetter(desired.DriveLetter, "driveLetter");
        string source = NormalizeDriveLetter(desired.SourceDriveLetter ?? "C", "sourceDriveLetter");
        int minimum = desired.MinimumSizeGb ?? 50;
        int margin = desired.SourceMinFreeSpaceGb ?? 100;
        if (minimum < 50 || margin < 0 || drive == source)
        {
            throw new DscResourceInputException("minimumSizeGb must be at least 50, sourceMinFreeSpaceGb must be nonnegative, and driveLetter must differ from sourceDriveLetter.");
        }

        ValidateLabel(desired.Label);
        return desired with
        {
            DriveLetter = drive,
            SourceDriveLetter = source,
            MinimumSizeGb = minimum,
            SourceMinFreeSpaceGb = margin,
            AutoShrinkSingleDisk = desired.AutoShrinkSingleDisk ?? true,
        };
    }

    private static void EnsureSafeVolume(string driveLetter, DevDriveVolumeInfo? volume)
    {
        if (volume is not null && !IsRaw(volume.FileSystem)
            && !(volume.IsDevDrive && string.Equals(volume.FileSystem, "ReFS", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                $"Drive {driveLetter}: is occupied by a formatted non-Dev-Drive volume ({volume.FileSystem}). It will never be reformatted. Choose an unused drive letter or manually prepare an unformatted partition after backing up your data.");
        }
    }

    internal static bool IsRaw(string? fileSystem) =>
        string.IsNullOrEmpty(fileSystem) || string.Equals(fileSystem, "RAW", StringComparison.OrdinalIgnoreCase);

    private static DevDriveProperties CreateState(DevDriveProperties desired, DevDriveVolumeInfo? volume) =>
        desired with
        {
            Exists = volume is not null,
            IsDevDrive = volume?.IsDevDrive ?? false,
            FileSystem = volume?.FileSystem,
            SizeGb = volume is null ? null : volume.SizeBytes / GiB,
            Label = volume?.Label,
        };

    private static List<string> GetDifferences(DevDriveProperties desired, DevDriveProperties actual)
    {
        List<string> differences = [];
        if (actual.Exists != true)
        {
            differences.Add("exists");
        }

        if (actual.IsDevDrive != true || !string.Equals(actual.FileSystem, "ReFS", StringComparison.OrdinalIgnoreCase))
        {
            differences.Add("isDevDrive");
        }

        if (actual.SizeGb is null || actual.SizeGb < desired.MinimumSizeGb)
        {
            differences.Add("sizeGb");
        }

        if (desired.Label is not null && !StringComparer.Ordinal.Equals(desired.Label, actual.Label))
        {
            differences.Add("label");
        }

        return differences;
    }
}