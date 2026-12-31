using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal sealed class PSResourceRepositoryListHandler(PSResourceRepositoryStore store)
    : DscSchemaResourceHandlerBase<PSResourceRepositoryListProperties>(
        ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryListProperties)
{
    public override string ResourceType => PSResourceRepositoryListResource.ResourceType;

    public override string CommandName => "ps-resource-repository-list";

    public override string Description => "Manage multiple Microsoft.PowerShell.PSResourceGet repository registrations in a single batch.";

    public override IReadOnlyList<string> Tags => ["PowerShell", "PSResourceGet", "Repository", "Batch"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf;

    protected override Task<PSResourceRepositoryListProperties> GetCoreAsync(
        PSResourceRepositoryListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateBatch(desired);
        Dictionary<string, PSResourceRepositoryEntry> existingByName = ReadExistingMap();
        List<string> drifted = EvaluateBatchDrift(desired.Repositories, existingByName);

        return Task.FromResult(new PSResourceRepositoryListProperties
        {
            Repositories = desired.Repositories,
            InSync = drifted.Count == 0,
            DriftedRepositories = drifted,
        });
    }

    protected override Task<DscResourceTestResult<PSResourceRepositoryListProperties>> TestCoreAsync(
        PSResourceRepositoryListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateBatch(desired);
        Dictionary<string, PSResourceRepositoryEntry> existingByName = ReadExistingMap();
        List<string> drifted = EvaluateBatchDrift(desired.Repositories, existingByName);

        PSResourceRepositoryListProperties actual = new()
        {
            Repositories = desired.Repositories,
            InSync = drifted.Count == 0,
            DriftedRepositories = drifted,
        };

        return Task.FromResult(drifted.Count == 0
            ? new DscResourceTestResult<PSResourceRepositoryListProperties>(actual, true, [])
            : new DscResourceTestResult<PSResourceRepositoryListProperties>(actual, false, ["repositories"]));
    }

    protected override Task<DscResourceSetResult<PSResourceRepositoryListProperties>> SetCoreAsync(
        PSResourceRepositoryListProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateBatch(desired);
        Dictionary<string, PSResourceRepositoryEntry> existingByName = ReadExistingMap();
        List<string> drifted = EvaluateBatchDrift(desired.Repositories, existingByName);

        PSResourceRepositoryListProperties before = new()
        {
            Repositories = desired.Repositories,
            InSync = drifted.Count == 0,
            DriftedRepositories = drifted,
        };

        if (drifted.Count == 0)
        {
            return Task.FromResult(new DscResourceSetResult<PSResourceRepositoryListProperties>(before, before, []));
        }

        HashSet<string> driftedSet = new(drifted, StringComparer.OrdinalIgnoreCase);
        List<PSResourceRepositoryBatchChange> changes = new(drifted.Count);
        foreach (PSResourceRepositoryProperties repo in desired.Repositories)
        {
            if (!driftedSet.Contains(repo.Name))
            {
                continue;
            }

            existingByName.TryGetValue(repo.Name, out PSResourceRepositoryEntry? existing);
            bool desiredExist = repo.Exist ?? true;
            if (!desiredExist)
            {
                changes.Add(new PSResourceRepositoryBatchChange(repo.Name, null, false));
            }
            else
            {
                (PSResourceRepositoryEntry entry, bool replaceCleanly) = PSResourceRepositoryHandler.BuildTargetEntry(repo, existing);
                changes.Add(new PSResourceRepositoryBatchChange(repo.Name, entry, replaceCleanly));
            }
        }

        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            store.ApplyBatch(changes);
        }

        PSResourceRepositoryListProperties after = before with
        {
            InSync = true,
            DriftedRepositories = [],
        };

        return Task.FromResult(new DscResourceSetResult<PSResourceRepositoryListProperties>(before, after, ["repositories"]));
    }

    private Dictionary<string, PSResourceRepositoryEntry> ReadExistingMap()
    {
        IReadOnlyList<PSResourceRepositoryEntry> all = store.ReadAll();
        Dictionary<string, PSResourceRepositoryEntry> map = new(all.Count, StringComparer.OrdinalIgnoreCase);
        foreach (PSResourceRepositoryEntry entry in all)
        {
            map[entry.Name] = entry;
        }

        return map;
    }

    private static List<string> EvaluateBatchDrift(
        IReadOnlyList<PSResourceRepositoryProperties> desiredRepositories,
        Dictionary<string, PSResourceRepositoryEntry> existingByName)
    {
        List<string> drifted = [];
        foreach (PSResourceRepositoryProperties repo in desiredRepositories)
        {
            PSResourceRepositoryProperties actual = existingByName.TryGetValue(repo.Name, out PSResourceRepositoryEntry? existing)
                ? PSResourceRepositoryHandler.ToProperties(existing)
                : new PSResourceRepositoryProperties { Name = repo.Name, Exist = false };

            if (PSResourceRepositoryHandler.EvaluateDrift(repo, actual).Count > 0)
            {
                drifted.Add(repo.Name);
            }
        }

        return drifted;
    }

    private static void ValidateBatch(PSResourceRepositoryListProperties desired)
    {
        if (desired.Repositories is null || desired.Repositories.Count == 0)
        {
            throw new DscResourceInputException("Parameter 'repositories' must contain at least one repository declaration.");
        }

        HashSet<string> seenNames = new(StringComparer.OrdinalIgnoreCase);
        foreach (PSResourceRepositoryProperties repo in desired.Repositories)
        {
            if (repo is null)
            {
                throw new DscResourceInputException("Parameter 'repositories' cannot contain null entries.");
            }

            PSResourceRepositoryHandler.ValidateForDesiredState(repo);
            if (!seenNames.Add(repo.Name))
            {
                throw new DscResourceInputException($"Duplicate repository name '{repo.Name}' in 'repositories'.");
            }
        }
    }
}