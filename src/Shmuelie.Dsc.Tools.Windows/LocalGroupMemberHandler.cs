using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class LocalGroupMemberHandler(
    IWindowsPlatform platform,
    ILocalGroupStore localGroupStore)
    : DscResourceHandlerBase<LocalGroupMemberProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.LocalGroupMemberProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "LocalGroupMember",
          "type": "object",
          "additionalProperties": false,
          "required": ["groupName", "members"],
          "properties": {
            "groupName": {
              "type": "string",
              "minLength": 1,
              "description": "The local Windows group name."
            },
            "members": {
              "type": "array",
              "minItems": 1,
              "items": { "type": "string", "minLength": 1 },
              "description": "Principals to ensure are members of the local group (additive)."
            },
            "currentMembers": {
              "type": "array",
              "readOnly": true,
              "items": { "type": "string" },
              "description": "Current member names in the local Windows group."
            }
          }
        }
        """;

    public override string ResourceType => LocalGroupMemberResource.ResourceType;

    public override string CommandName => "local-group-member";

    public override string Description => "Ensure principals belong to a local Windows group additively.";

    public override IReadOnlyList<string> Tags => ["Windows", "Security", "LocalGroup"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static bool IsMemberPresent(string desiredMember, IReadOnlyList<string> existingMembers)
    {
        bool isQualified = desiredMember.Contains('\\', StringComparison.Ordinal);
        foreach (string existing in existingMembers)
        {
            if (string.IsNullOrWhiteSpace(existing))
            {
                continue;
            }

            if (string.Equals(existing, desiredMember, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!isQualified)
            {
                int sep = existing.LastIndexOf('\\');
                string leaf = sep >= 0 ? existing[(sep + 1)..] : existing;
                if (string.Equals(leaf, desiredMember, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    protected override Task<LocalGroupMemberProperties> GetCoreAsync(
        LocalGroupMemberProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        List<string> normalizedMembers = ValidateAndNormalizeMembers(desired);
        IReadOnlyList<string> current = localGroupStore.GetMembers(desired.GroupName);

        return Task.FromResult(new LocalGroupMemberProperties
        {
            GroupName = desired.GroupName,
            Members = normalizedMembers,
            CurrentMembers = [.. current],
        });
    }

    protected override async Task<DscResourceTestResult<LocalGroupMemberProperties>> TestCoreAsync(
        LocalGroupMemberProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        LocalGroupMemberProperties actual = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> current = actual.CurrentMembers ?? [];
        bool inDesiredState = actual.Members.All(m => IsMemberPresent(m, current));

        return new DscResourceTestResult<LocalGroupMemberProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["members"]);
    }

    protected override async Task<DscResourceSetResult<LocalGroupMemberProperties>> SetCoreAsync(
        LocalGroupMemberProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        List<string> normalizedMembers = ValidateAndNormalizeMembers(desired);

        LocalGroupMemberProperties before = await GetCoreAsync(desired, context, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> current = before.CurrentMembers ?? [];
        List<string> missing = [.. normalizedMembers.Where(m => !IsMemberPresent(m, current))];

        if (missing.Count == 0)
        {
            return new DscResourceSetResult<LocalGroupMemberProperties>(before, before, []);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            List<string> projected = [.. current, .. missing];
            LocalGroupMemberProperties projectedAfter = new()
            {
                GroupName = desired.GroupName,
                Members = normalizedMembers,
                CurrentMembers = projected,
            };
            return new DscResourceSetResult<LocalGroupMemberProperties>(before, projectedAfter, ["members"]);
        }

        localGroupStore.AddMembers(desired.GroupName, missing);
        IReadOnlyList<string> updatedCurrent = localGroupStore.GetMembers(desired.GroupName);
        LocalGroupMemberProperties after = new()
        {
            GroupName = desired.GroupName,
            Members = normalizedMembers,
            CurrentMembers = [.. updatedCurrent],
        };

        return new DscResourceSetResult<LocalGroupMemberProperties>(before, after, ["members"]);
    }

    private static List<string> ValidateAndNormalizeMembers(LocalGroupMemberProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.GroupName))
        {
            throw new DscResourceInputException("Property 'groupName' is required and cannot be empty.");
        }

        List<string> normalized = [];
        if (desired.Members is not null)
        {
            foreach (string? member in desired.Members)
            {
                if (!string.IsNullOrWhiteSpace(member))
                {
                    normalized.Add(member);
                }
            }
        }

        if (normalized.Count == 0)
        {
            throw new DscResourceInputException("Property 'members' must contain at least one non-empty principal.");
        }

        return normalized;
    }
}