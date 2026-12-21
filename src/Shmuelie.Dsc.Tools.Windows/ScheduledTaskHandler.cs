using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.Windows;

namespace Shmuelie.Dsc.Tools.Windows;

internal sealed class ScheduledTaskHandler(
    IWindowsPlatform platform,
    IScheduledTaskStore taskStore)
    : DscResourceHandlerBase<ScheduledTaskProperties>(
        ShmuelieWindowsResourcesJsonSerializerContext.Default.ScheduledTaskProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "ScheduledTask",
          "type": "object",
          "additionalProperties": false,
          "required": ["name"],
          "properties": {
            "name": {
              "type": "string",
              "minLength": 1,
              "description": "Scheduled task name."
            },
            "xmlPath": {
              "type": "string",
              "description": "Optional path to an exported scheduled task XML file (mutually exclusive with execute)."
            },
            "execute": {
              "type": "string",
              "description": "Executable path or command for the task action when not using xmlPath."
            },
            "arguments": {
              "type": "string",
              "description": "Optional arguments passed to execute."
            },
            "groupId": {
              "type": "string",
              "description": "Optional group SID or name for the task principal (mutually exclusive with userId)."
            },
            "userId": {
              "type": "string",
              "description": "Optional user account for the task principal (mutually exclusive with groupId)."
            },
            "runLevel": {
              "type": "string",
              "enum": ["Limited", "LeastPrivilege", "Highest", "HighestAvailable"],
              "description": "Optional privilege level."
            },
            "triggerAtLogOn": {
              "type": "boolean",
              "description": "When true, configures/verifies a logon trigger."
            },
            "allowStartIfOnBatteries": {
              "type": "boolean",
              "description": "When true, allows starting on batteries and avoids stopping on battery switch."
            },
            "executionTimeLimitHours": {
              "type": "integer",
              "minimum": 0,
              "description": "Optional execution time limit in hours."
            },
            "registered": {
              "type": "boolean",
              "readOnly": true,
              "description": "Indicates whether the scheduled task is currently registered."
            }
          }
        }
        """;

    public override string ResourceType => ScheduledTaskResource.ResourceType;

    public override string CommandName => "scheduled-task";

    public override string Description => "Register and verify a Windows scheduled task from XML or properties.";

    public override IReadOnlyList<string> Tags => ["Windows", "TaskScheduler", "ScheduledTask"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal static string NormalizeRunLevel(string? runLevel)
    {
        if (string.IsNullOrWhiteSpace(runLevel))
        {
            return string.Empty;
        }

        return runLevel.Trim().ToLowerInvariant() switch
        {
            "limited" or "leastprivilege" => "Limited",
            "highest" or "highestavailable" => "Highest",
            _ => throw new DscResourceInputException(
                $"Property 'runLevel' must be 'Limited', 'LeastPrivilege', 'Highest', or 'HighestAvailable' (got '{runLevel}')."),
        };
    }

    protected override async Task<ScheduledTaskProperties> GetCoreAsync(
        ScheduledTaskProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        ScheduledTaskInfo? task = await taskStore.GetTaskAsync(desired.Name, cancellationToken).ConfigureAwait(false);
        return ToProperties(desired, task);
    }

    protected override async Task<DscResourceTestResult<ScheduledTaskProperties>> TestCoreAsync(
        ScheduledTaskProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        ScheduledTaskInfo? task = await taskStore.GetTaskAsync(desired.Name, cancellationToken).ConfigureAwait(false);
        ScheduledTaskProperties actual = ToProperties(desired, task);
        bool inDesiredState = task is not null && MatchesDesired(desired, task);

        return new DscResourceTestResult<ScheduledTaskProperties>(
            actual,
            inDesiredState,
            inDesiredState ? [] : ["registered"]);
    }

    protected override async Task<DscResourceSetResult<ScheduledTaskProperties>> SetCoreAsync(
        ScheduledTaskProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        WindowsHostFactory.EnsureWindows(platform, ResourceType);
        ValidateInput(desired);

        ScheduledTaskInfo? existing = await taskStore.GetTaskAsync(desired.Name, cancellationToken).ConfigureAwait(false);
        ScheduledTaskProperties before = ToProperties(desired, existing);

        if (existing is not null && MatchesDesired(desired, existing))
        {
            return new DscResourceSetResult<ScheduledTaskProperties>(before, before, []);
        }

        string xmlToRegister;
        if (!string.IsNullOrWhiteSpace(desired.XmlPath))
        {
            string resolvedXml = Path.GetFullPath(desired.XmlPath);
            if (!File.Exists(resolvedXml))
            {
                throw new FileNotFoundException($"Scheduled task XML file '{desired.XmlPath}' does not exist.", resolvedXml);
            }

            xmlToRegister = await File.ReadAllTextAsync(resolvedXml, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            string normalizedRunLevel = NormalizeRunLevel(desired.RunLevel);
            string? effectiveUserId = desired.UserId;
            if (string.IsNullOrWhiteSpace(desired.GroupId)
                && string.IsNullOrWhiteSpace(effectiveUserId)
                && !string.IsNullOrWhiteSpace(normalizedRunLevel))
            {
                effectiveUserId = Environment.UserDomainName is { Length: > 0 } domain
                    ? $"{domain}\\{Environment.UserName}"
                    : Environment.UserName;
            }

            xmlToRegister = SchtasksScheduledTaskStore.BuildTaskXml(
                desired.Execute!,
                desired.Arguments,
                desired.GroupId,
                effectiveUserId,
                normalizedRunLevel,
                desired.TriggerAtLogOn == true,
                desired.AllowStartIfOnBatteries == true,
                desired.ExecutionTimeLimitHours ?? 0);
        }

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            ScheduledTaskProperties projected = desired with { Registered = true };
            return new DscResourceSetResult<ScheduledTaskProperties>(before, projected, ["registered"]);
        }

        await taskStore.RegisterTaskXmlAsync(desired.Name, xmlToRegister, cancellationToken).ConfigureAwait(false);
        ScheduledTaskInfo? registered = await taskStore.GetTaskAsync(desired.Name, cancellationToken).ConfigureAwait(false);
        ScheduledTaskProperties after = registered is not null
            ? ToProperties(desired, registered)
            : desired with { Registered = true };

        return new DscResourceSetResult<ScheduledTaskProperties>(before, after, ["registered"]);
    }

    private static bool MatchesDesired(ScheduledTaskProperties desired, ScheduledTaskInfo actual)
    {
        if (!string.IsNullOrWhiteSpace(desired.XmlPath))
        {
            string resolvedXml = Path.GetFullPath(desired.XmlPath);
            if (!File.Exists(resolvedXml))
            {
                return false;
            }

            ScheduledTaskInfo expectedFromXml = SchtasksScheduledTaskStore.ParseTaskXml(
                desired.Name,
                File.ReadAllText(resolvedXml));

            if (expectedFromXml.Actions.Count > 0)
            {
                ScheduledTaskActionInfo expectedAction = expectedFromXml.Actions[0];
                bool actionMatched = actual.Actions.Any(a =>
                    string.Equals(a.Execute, expectedAction.Execute, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(a.Arguments, expectedAction.Arguments, StringComparison.Ordinal));
                if (!actionMatched)
                {
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(expectedFromXml.UserId)
                && !string.Equals(actual.UserId, expectedFromXml.UserId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(expectedFromXml.GroupId)
                && !string.Equals(actual.GroupId, expectedFromXml.GroupId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(expectedFromXml.RunLevel))
            {
                string actualLevel = TryNormalizeRunLevel(actual.RunLevel);
                string expectedLevel = NormalizeRunLevel(expectedFromXml.RunLevel);
                if (!string.Equals(actualLevel, expectedLevel, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        string desiredArgs = desired.Arguments ?? string.Empty;
        bool hasMatchingAction = actual.Actions.Any(a =>
            string.Equals(a.Execute, desired.Execute, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.Arguments, desiredArgs, StringComparison.Ordinal));
        if (!hasMatchingAction)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(desired.GroupId)
            && !string.Equals(actual.GroupId, desired.GroupId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(desired.UserId)
            && !string.Equals(actual.UserId, desired.UserId, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(desired.RunLevel))
        {
            string actualLevel = TryNormalizeRunLevel(actual.RunLevel);
            string expectedLevel = NormalizeRunLevel(desired.RunLevel);
            if (!string.Equals(actualLevel, expectedLevel, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (desired.TriggerAtLogOn == true && !actual.HasLogonTrigger)
        {
            return false;
        }

        if (desired.AllowStartIfOnBatteries == true && !actual.AllowStartIfOnBatteries)
        {
            return false;
        }

        if (desired.ExecutionTimeLimitHours is > 0)
        {
            if (actual.ExecutionTimeLimit != TimeSpan.FromHours(desired.ExecutionTimeLimitHours.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static ScheduledTaskProperties ToProperties(ScheduledTaskProperties desired, ScheduledTaskInfo? task)
    {
        ScheduledTaskActionInfo? firstAction = task?.Actions.FirstOrDefault();
        return new ScheduledTaskProperties
        {
            Name = desired.Name,
            XmlPath = desired.XmlPath,
            Execute = firstAction?.Execute ?? string.Empty,
            Arguments = firstAction?.Arguments ?? string.Empty,
            GroupId = task?.GroupId ?? string.Empty,
            UserId = task?.UserId ?? string.Empty,
            RunLevel = task is null ? string.Empty : TryNormalizeRunLevel(task.RunLevel),
            TriggerAtLogOn = desired.TriggerAtLogOn,
            AllowStartIfOnBatteries = desired.AllowStartIfOnBatteries,
            ExecutionTimeLimitHours = desired.ExecutionTimeLimitHours,
            Registered = task is not null,
        };
    }

    private static string TryNormalizeRunLevel(string? runLevel)
    {
        if (string.IsNullOrWhiteSpace(runLevel))
        {
            return string.Empty;
        }

        return runLevel.Trim().ToLowerInvariant() switch
        {
            "limited" or "leastprivilege" => "Limited",
            "highest" or "highestavailable" => "Highest",
            _ => runLevel.Trim(),
        };
    }

    private static void ValidateInput(ScheduledTaskProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Name))
        {
            throw new DscResourceInputException("Property 'name' is required and cannot be empty.");
        }

        bool hasXml = !string.IsNullOrWhiteSpace(desired.XmlPath);
        bool hasExecute = !string.IsNullOrWhiteSpace(desired.Execute);
        if (hasXml && hasExecute)
        {
            throw new DscResourceInputException("Specify either 'xmlPath' or 'execute', not both.");
        }

        if (!hasXml && !hasExecute)
        {
            throw new DscResourceInputException("Either 'xmlPath' or 'execute' must be specified.");
        }

        if (!string.IsNullOrWhiteSpace(desired.GroupId) && !string.IsNullOrWhiteSpace(desired.UserId))
        {
            throw new DscResourceInputException("Specify either 'groupId' or 'userId', not both.");
        }

        if (!string.IsNullOrWhiteSpace(desired.RunLevel))
        {
            _ = NormalizeRunLevel(desired.RunLevel);
        }

        if (desired.ExecutionTimeLimitHours is < 0)
        {
            throw new DscResourceInputException("Property 'executionTimeLimitHours' must not be negative.");
        }
    }
}