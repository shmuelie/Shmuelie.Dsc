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
        List<string> diff = EvaluateDrift(desired, actual);
        return new DscResourceTestResult<PSResourceRepositoryProperties>(actual, diff.Count == 0, diff);
    }

    internal static List<string> EvaluateDrift(PSResourceRepositoryProperties desired, PSResourceRepositoryProperties actual)
    {
        bool desiredExist = desired.Exist ?? true;

        List<string> diff = [];
        if (!desiredExist)
        {
            if (actual.Exist == true)
            {
                diff.Add("_exist");
            }

            return diff;
        }

        if (actual.Exist != true)
        {
            diff.Add("_exist");
            return diff;
        }

        if (desired.Uri is not null
            && !PSResourceRepositoryStore.AreUrisEquivalent(actual.Uri, desired.Uri))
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

        return diff;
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
        (PSResourceRepositoryEntry entry, bool replaceCleanly) = BuildTargetEntry(desired, existing);

        if (context.ExecutionType == DscExecutionKind.Actual)
        {
            if (replaceCleanly)
            {
                store.Remove(desired.Name);
            }

            store.Upsert(entry);
        }

        PSResourceRepositoryProperties after = ToProperties(entry);
        return new DscResourceSetResult<PSResourceRepositoryProperties>(test.ActualState, after, test.DifferingProperties);
    }

    internal static (PSResourceRepositoryEntry Entry, bool ReplaceCleanly) BuildTargetEntry(
        PSResourceRepositoryProperties desired,
        PSResourceRepositoryEntry? existing)
    {
        bool preserveExisting = desired.PreserveExistingOptions ?? false;

        string targetUrl = desired.Uri ?? existing?.Url
            ?? throw new DscResourceInputException($"Parameter 'uri' is required when registering new repository '{desired.Name}'.");
        string targetApi = desired.ApiVersion ?? existing?.ApiVersion ?? InferApiVersion(targetUrl);
        bool targetTrusted = desired.Trusted ?? true;
        int targetPriority = preserveExisting && existing is not null
            ? existing.Priority
            : desired.Priority ?? existing?.Priority ?? 50;
        string targetCred = preserveExisting && existing is not null
            ? existing.CredentialProvider
            : desired.CredentialProvider is not null
                ? PSResourceRepositoryStore.NormalizeCredentialProvider(desired.CredentialProvider)
                : existing?.CredentialProvider ?? InferCredentialProvider(targetUrl);

        PSResourceRepositoryEntry entry = new(
            desired.Name,
            targetUrl,
            targetApi,
            targetPriority,
            targetTrusted,
            targetCred);

        bool replaceCleanly = existing is not null
            && !preserveExisting
            && !StringComparer.OrdinalIgnoreCase.Equals(existing.CredentialProvider, targetCred);

        return (entry, replaceCleanly);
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

    internal static PSResourceRepositoryProperties ToProperties(PSResourceRepositoryEntry entry) =>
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

    internal static string InferCredentialProvider(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return string.Empty;
        }

        if (PSResourceRepositoryStore.TryNormalizeUriForComparison(uri, out _, out bool isFile) && isFile)
        {
            return string.Empty;
        }

        if (!Uri.TryCreate(uri.Trim(), UriKind.Absolute, out Uri? parsed)
            || (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
        {
            return string.Empty;
        }

        string host = parsed.Host.TrimEnd('.');
        if (string.Equals(host, "pkgs.dev.azure.com", StringComparison.OrdinalIgnoreCase)
            || (host.EndsWith(".pkgs.visualstudio.com", StringComparison.OrdinalIgnoreCase)
                && host.Length > ".pkgs.visualstudio.com".Length))
        {
            return "AzArtifacts";
        }

        return string.Empty;
    }

    private static string InferApiVersion(string uri)
    {
        if (PSResourceRepositoryStore.TryNormalizeUriForComparison(uri, out _, out bool isFile) && isFile)
        {
            return "Local";
        }

        if (uri.EndsWith("index.json", StringComparison.OrdinalIgnoreCase))
        {
            return "V3";
        }

        return "Auto";
    }

    internal static void ValidateName(string name)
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

    internal static void ValidateForDesiredState(PSResourceRepositoryProperties desired)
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

        if (desired.Uri is not null
            && !PSResourceRepositoryStore.TryNormalizeUriForComparison(desired.Uri, out _, out _))
        {
            throw new DscResourceInputException($"Parameter 'uri' value '{desired.Uri}' is not a valid absolute URI or local/UNC path.");
        }
    }
}