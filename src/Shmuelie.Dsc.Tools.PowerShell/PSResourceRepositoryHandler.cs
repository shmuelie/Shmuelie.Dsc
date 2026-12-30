using System.Text.Json;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.PowerShell;

namespace Shmuelie.Dsc.Tools.PowerShell;

internal sealed class PSResourceRepositoryHandler(PSResourceRepositoryStore store)
    : DscSchemaResourceHandlerBase<PSResourceRepositoryProperties>(
        ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryProperties),
      IDscResourceHandler
{
    private static readonly HashSet<string> AllowedApiVersions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Auto",
        "V2",
        "V3",
        "Local",
        "ContainerRegistry",
        "NuGetServer",
    };

    public override string ResourceType => PSResourceRepositoryResource.ResourceType;

    public override string CommandName => "ps-resource-repository";

    public override string Description => "Manage a Microsoft.PowerShell.PSResourceGet repository registration.";

    public override IReadOnlyList<string> Tags => ["PowerShell", "PSResourceGet", "Repository"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get
        | DscResourceCapabilities.Test
        | DscResourceCapabilities.Set
        | DscResourceCapabilities.WhatIf
        | DscResourceCapabilities.Delete
        | DscResourceCapabilities.Export;

    public override bool HandlesExist => true;

    protected override Task<PSResourceRepositoryProperties> GetCoreAsync(
        PSResourceRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateName(desired.Name);
        PSResourceRepositoryEntry? entry = store.Find(desired.Name);
        if (entry is null)
        {
            return Task.FromResult(new PSResourceRepositoryProperties
            {
                Name = desired.Name,
                Exist = false,
            });
        }

        return Task.FromResult(ToProperties(entry));
    }

    protected override async Task<DscResourceTestResult<PSResourceRepositoryProperties>> TestCoreAsync(
        PSResourceRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        PSResourceRepositoryProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (!desiredExist)
        {
            if (actual.Exist == true)
            {
                diff.Add("_exist");
            }

            return new DscResourceTestResult<PSResourceRepositoryProperties>(actual, diff.Count == 0, diff);
        }

        if (actual.Exist != true)
        {
            diff.Add("_exist");
            return new DscResourceTestResult<PSResourceRepositoryProperties>(actual, false, diff);
        }

        if (desired.Uri is not null
            && !StringComparer.OrdinalIgnoreCase.Equals(
                PSResourceRepositoryStore.NormalizeUriForComparison(actual.Uri),
                PSResourceRepositoryStore.NormalizeUriForComparison(desired.Uri)))
        {
            diff.Add("uri");
        }

        bool desiredTrusted = desired.Trusted ?? true;
        if (actual.Trusted != desiredTrusted)
        {
            diff.Add("trusted");
        }

        if (desired.ApiVersion is not null
            && !StringComparer.OrdinalIgnoreCase.Equals(actual.ApiVersion, desired.ApiVersion))
        {
            diff.Add("apiVersion");
        }

        bool preserveExisting = desired.PreserveExistingOptions ?? false;
        if (!preserveExisting)
        {
            if (desired.Priority is { } desiredPriority && actual.Priority != desiredPriority)
            {
                diff.Add("priority");
            }

            if (desired.CredentialProvider is not null)
            {
                string actualCred = PSResourceRepositoryStore.NormalizeCredentialProvider(actual.CredentialProvider);
                string desiredCred = PSResourceRepositoryStore.NormalizeCredentialProvider(desired.CredentialProvider);
                if (!StringComparer.OrdinalIgnoreCase.Equals(actualCred, desiredCred))
                {
                    diff.Add("credentialProvider");
                }
            }
        }

        return new DscResourceTestResult<PSResourceRepositoryProperties>(actual, diff.Count == 0, diff);
    }

    protected override async Task<DscResourceSetResult<PSResourceRepositoryProperties>> SetCoreAsync(
        PSResourceRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateForDesiredState(desired);
        DscResourceTestResult<PSResourceRepositoryProperties> test = await TestCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        if (test.InDesiredState)
        {
            return new DscResourceSetResult<PSResourceRepositoryProperties>(test.ActualState, test.ActualState, []);
        }

        bool desiredExist = desired.Exist ?? true;
        if (!desiredExist)
        {
            PSResourceRepositoryProperties absent = new() { Name = desired.Name, Exist = false };
            if (context.ExecutionType == DscExecutionKind.Actual)
            {
                store.Remove(desired.Name);
            }

            return new DscResourceSetResult<PSResourceRepositoryProperties>(test.ActualState, absent, test.DifferingProperties);
        }

        PSResourceRepositoryEntry? existing = store.Find(desired.Name);
        bool preserveExisting = desired.PreserveExistingOptions ?? false;

        string targetUrl = desired.Uri ?? existing?.Url
            ?? throw new DscResourceInputException("Parameter 'uri' is required when registering a new repository.");
        string targetApi = desired.ApiVersion ?? existing?.ApiVersion ?? InferApiVersion(targetUrl);
        bool targetTrusted = desired.Trusted ?? true;
        int targetPriority = preserveExisting && existing is not null
            ? existing.Priority
            : desired.Priority ?? existing?.Priority ?? 50;
        string targetCred = preserveExisting && existing is not null
            ? existing.CredentialProvider
            : desired.CredentialProvider is not null
                ? PSResourceRepositoryStore.NormalizeCredentialProvider(desired.CredentialProvider)
                : existing?.CredentialProvider ?? string.Empty;

        PSResourceRepositoryEntry entry = new(
            desired.Name,
            targetUrl,
            targetApi,
            targetPriority,
            targetTrusted,
            targetCred);

        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            // When credentialProvider drifts and preserveExistingOptions is false, remove and re-write cleanly.
            if (existing is not null
                && !preserveExisting
                && !StringComparer.OrdinalIgnoreCase.Equals(existing.CredentialProvider, targetCred))
            {
                store.Remove(desired.Name);
            }

            store.Upsert(entry);
        }

        PSResourceRepositoryProperties after = ToProperties(entry);
        return new DscResourceSetResult<PSResourceRepositoryProperties>(test.ActualState, after, test.DifferingProperties);
    }

    protected override Task DeleteCoreAsync(
        PSResourceRepositoryProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ValidateName(desired.Name);
        store.Remove(desired.Name);
        return Task.CompletedTask;
    }

    Task<DscConfigurationDocument> IDscResourceHandler.ExportAsync(
        JsonElement? properties,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(ExportAll());
    }

    protected override Task<DscConfigurationDocument> ExportCoreAsync(
        PSResourceRepositoryProperties? filter,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(ExportAll());
    }

    private DscConfigurationDocument ExportAll()
    {
        IReadOnlyList<PSResourceRepositoryEntry> entries = store.ReadAll();
        if (entries.Count == 0)
        {
            return PowerShellHostFactory.EmptyExportDocument();
        }

        List<PSResourceRepositoryResource> resources = new(entries.Count);
        foreach (PSResourceRepositoryEntry entry in entries.OrderBy(static e => e.Name, StringComparer.OrdinalIgnoreCase))
        {
            resources.Add(new PSResourceRepositoryResource
            {
                Name = $"psresource-repo-{entry.Name}",
                Properties = ToProperties(entry),
            });
        }

        return PowerShellHostFactory.CreateExportDocument(
            resources,
            ShmueliePowerShellResourcesJsonSerializerContext.Default.PSResourceRepositoryResource);
    }

    private static PSResourceRepositoryProperties ToProperties(PSResourceRepositoryEntry entry) =>
        new()
        {
            Name = entry.Name,
            Uri = string.IsNullOrEmpty(entry.Url) ? null : entry.Url,
            Trusted = entry.Trusted,
            Priority = entry.Priority,
            ApiVersion = entry.ApiVersion,
            CredentialProvider = entry.CredentialProvider,
            Exist = true,
        };

    private static string InferApiVersion(string uri)
    {
        if (uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
            || uri.StartsWith(@"\\", StringComparison.Ordinal)
            || Path.IsPathRooted(uri))
        {
            return "Local";
        }

        if (uri.EndsWith("index.json", StringComparison.OrdinalIgnoreCase))
        {
            return "V3";
        }

        return "Auto";
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DscResourceInputException("Parameter 'name' must be a non-empty string.");
        }

        if (name.TrimStart().StartsWith('-'))
        {
            throw new DscResourceInputException("Parameter 'name' cannot start with '-'.");
        }

        foreach (char c in name)
        {
            if (char.IsControl(c))
            {
                throw new DscResourceInputException("Parameter 'name' contains disallowed control characters.");
            }
        }
    }

    private static void ValidateForDesiredState(PSResourceRepositoryProperties desired)
    {
        ValidateName(desired.Name);
        if (desired.Priority is < 0 or > 100)
        {
            throw new DscResourceInputException("Parameter 'priority' must be between 0 and 100.");
        }

        if (desired.ApiVersion is not null && !AllowedApiVersions.Contains(desired.ApiVersion))
        {
            throw new DscResourceInputException($"Parameter 'apiVersion' value '{desired.ApiVersion}' is not valid.");
        }

        if (desired.Uri is not null && string.IsNullOrWhiteSpace(desired.Uri))
        {
            throw new DscResourceInputException("Parameter 'uri' cannot be empty or whitespace.");
        }
    }
}