using System.Text.RegularExpressions;
using Shmuelie.Dsc.Hosting;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Shmuelie.DevTools;

namespace Shmuelie.Dsc.Tools.DevTools;

internal sealed partial class NuGetSourceHandler(IDscToolProcessRunner processRunner)
    : DscResourceHandlerBase<NuGetSourceProperties>(
        ShmuelieDevToolsResourcesJsonSerializerContext.Default.NuGetSourceProperties)
{
    private const string SchemaJson = """
        {
          "$schema": "https://json-schema.org/draft/2020-12/schema",
          "title": "NuGetSource",
          "type": "object",
          "additionalProperties": false,
          "required": ["name"],
          "properties": {
            "name": {
              "type": "string",
              "minLength": 1,
              "description": "NuGet package source name."
            },
            "source": {
              "type": "string",
              "description": "Package source URL or path (required when adding a missing source)."
            },
            "urlPattern": {
              "type": "string",
              "description": "Optional regular expression matched against registered source URLs."
            },
            "enabled": {
              "type": "boolean",
              "default": true,
              "description": "Whether the NuGet package source should be enabled (true) or disabled (false)."
            }
          }
        }
        """;

    public override string ResourceType => NuGetSourceResource.ResourceType;

    public override string CommandName => "nuget-source";

    public override string Description => "Ensure a NuGet package source is registered and enabled or disabled via dotnet nuget.";

    public override IReadOnlyList<string> Tags => ["DevTools", "DotNet", "NuGet"];

    public override DscResourceCapabilities Capabilities =>
        DscResourceCapabilities.Get | DscResourceCapabilities.Test | DscResourceCapabilities.Set | DscResourceCapabilities.WhatIf;

    public override string JsonSchemaText => SchemaJson;

    internal sealed record ParsedNuGetSource(string Name, string Url, bool Enabled);

    internal static IReadOnlyList<ParsedNuGetSource> ParseDetailedOutput(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        string clean = DscToolProcessRunner.StripAnsiSequences(output);
        string[] lines = clean.Split(["\r\n", "\n"], StringSplitOptions.None);
        List<ParsedNuGetSource> results = [];

        for (int i = 0; i < lines.Length; i++)
        {
            Match header = SourceHeaderRegex().Match(lines[i]);
            if (!header.Success)
            {
                continue;
            }

            string name = header.Groups[1].Value.Trim();
            bool enabled = string.Equals(header.Groups[2].Value, "Enabled", StringComparison.OrdinalIgnoreCase);
            string url = string.Empty;

            if (i + 1 < lines.Length)
            {
                string nextLine = lines[i + 1];
                if (IndentedLineRegex().IsMatch(nextLine) && !SourceHeaderRegex().IsMatch(nextLine))
                {
                    url = nextLine.Trim();
                    i++;
                }
            }

            results.Add(new ParsedNuGetSource(name, url, enabled));
        }

        return results;
    }

    internal static ParsedNuGetSource? FindSource(
        IReadOnlyList<ParsedNuGetSource> sources,
        string name,
        Regex? urlPattern)
    {
        foreach (ParsedNuGetSource item in sources)
        {
            if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        if (urlPattern is not null)
        {
            foreach (ParsedNuGetSource item in sources)
            {
                if (!string.IsNullOrEmpty(item.Url) && urlPattern.IsMatch(item.Url))
                {
                    return item;
                }
            }
        }

        return null;
    }

    protected override async Task<NuGetSourceProperties> GetCoreAsync(
        NuGetSourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Regex? urlPattern = ValidateInput(desired);
        (ParsedNuGetSource? found, bool _) = await LookupSourceAsync(desired, urlPattern, context, cancellationToken).ConfigureAwait(false);
        return ToProperties(desired, found);
    }

    protected override async Task<DscResourceTestResult<NuGetSourceProperties>> TestCoreAsync(
        NuGetSourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Regex? urlPattern = ValidateInput(desired);
        bool desiredEnabled = desired.Enabled ?? true;

        (ParsedNuGetSource? found, bool _) = await LookupSourceAsync(desired, urlPattern, context, cancellationToken).ConfigureAwait(false);
        NuGetSourceProperties actual = ToProperties(desired, found);

        bool inDesiredState;
        IReadOnlyList<string> diffProperties;

        if (!desiredEnabled)
        {
            // Disabling an absent source is already compliant.
            inDesiredState = found is null || !found.Enabled;
            diffProperties = inDesiredState ? [] : ["enabled"];
        }
        else if (found is null)
        {
            inDesiredState = false;
            diffProperties = ["source", "enabled"];
        }
        else if (!found.Enabled)
        {
            inDesiredState = false;
            diffProperties = ["enabled"];
        }
        else
        {
            inDesiredState = true;
            diffProperties = [];
        }

        return new DscResourceTestResult<NuGetSourceProperties>(actual, inDesiredState, diffProperties);
    }

    protected override async Task<DscResourceSetResult<NuGetSourceProperties>> SetCoreAsync(
        NuGetSourceProperties desired,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        Regex? urlPattern = ValidateInput(desired);
        bool desiredEnabled = desired.Enabled ?? true;

        (ParsedNuGetSource? found, bool dotnetAvailable) = await LookupSourceAsync(desired, urlPattern, context, cancellationToken).ConfigureAwait(false);
        NuGetSourceProperties before = ToProperties(desired, found);

        if (found is not null)
        {
            if (found.Enabled == desiredEnabled)
            {
                return new DscResourceSetResult<NuGetSourceProperties>(before, before, []);
            }

            NuGetSourceProperties afterToggle = new()
            {
                Name = found.Name,
                Source = found.Url,
                UrlPattern = desired.UrlPattern,
                Enabled = desiredEnabled,
            };

            if (context.ExecutionType == DscExecutionKind.WhatIf)
            {
                return new DscResourceSetResult<NuGetSourceProperties>(before, afterToggle, ["enabled"]);
            }

            string dotnet = DevToolsHostFactory.ResolveWithRefresh(processRunner, "dotnet")
                ?? throw new InvalidOperationException("dotnet CLI is not installed or not found on PATH.");

            string action = desiredEnabled ? "enable" : "disable";
            DscToolProcessResult toggleResult = await processRunner.RunAsync(
                dotnet,
                ["nuget", action, "source", found.Name],
                timeout: null,
                cancellationToken).ConfigureAwait(false);

            if (!toggleResult.Found || toggleResult.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"dotnet nuget {action} source '{found.Name}' failed (exit {toggleResult.ExitCode}): {DevToolsHostFactory.CombineOutput(toggleResult).Trim()}");
            }

            return new DscResourceSetResult<NuGetSourceProperties>(before, afterToggle, ["enabled"]);
        }

        if (!desiredEnabled)
        {
            return new DscResourceSetResult<NuGetSourceProperties>(before, before, []);
        }

        if (string.IsNullOrWhiteSpace(desired.Source))
        {
            throw new DscResourceInputException(
                $"NuGet source '{desired.Name}' is not registered and property 'source' was not provided to add it.");
        }

        NuGetSourceProperties afterAdd = new()
        {
            Name = desired.Name,
            Source = desired.Source,
            UrlPattern = desired.UrlPattern,
            Enabled = true,
        };

        if (context.ExecutionType == DscExecutionKind.WhatIf)
        {
            return new DscResourceSetResult<NuGetSourceProperties>(before, afterAdd, ["source", "enabled"]);
        }

        string dotnetExe = (dotnetAvailable ? DevToolsHostFactory.ResolveWithRefresh(processRunner, "dotnet") : null)
            ?? throw new InvalidOperationException("dotnet CLI is not installed or not found on PATH.");

        DscToolProcessResult addResult = await processRunner.RunAsync(
            dotnetExe,
            ["nuget", "add", "source", desired.Source, "--name", desired.Name],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!addResult.Found || addResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"dotnet nuget add source '{desired.Name}' failed (exit {addResult.ExitCode}): {DevToolsHostFactory.CombineOutput(addResult).Trim()}");
        }

        return new DscResourceSetResult<NuGetSourceProperties>(before, afterAdd, ["source", "enabled"]);
    }

    private async Task<(ParsedNuGetSource? Found, bool DotnetAvailable)> LookupSourceAsync(
        NuGetSourceProperties desired,
        Regex? urlPattern,
        DscResourceContext context,
        CancellationToken cancellationToken)
    {
        string? dotnet = DevToolsHostFactory.ResolveWithRefresh(processRunner, "dotnet");
        if (dotnet is null)
        {
            await context.TraceAsync(DscMessageLevel.Information, "dotnet CLI was not found on PATH; reporting source absent.", cancellationToken).ConfigureAwait(false);
            return (null, false);
        }

        DscToolProcessResult result = await processRunner.RunAsync(
            dotnet,
            ["nuget", "list", "source", "--format", "Detailed"],
            timeout: null,
            cancellationToken).ConfigureAwait(false);

        if (!result.Found || result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"dotnet nuget list source --format Detailed failed (exit {result.ExitCode}): {DevToolsHostFactory.CombineOutput(result).Trim()}");
        }

        IReadOnlyList<ParsedNuGetSource> sources = ParseDetailedOutput(result.StandardOutput);
        return (FindSource(sources, desired.Name, urlPattern), true);
    }

    private static NuGetSourceProperties ToProperties(NuGetSourceProperties desired, ParsedNuGetSource? found)
    {
        if (found is null)
        {
            return new NuGetSourceProperties
            {
                Name = desired.Name,
                Source = string.Empty,
                UrlPattern = desired.UrlPattern,
                Enabled = false,
            };
        }

        return new NuGetSourceProperties
        {
            Name = found.Name,
            Source = found.Url,
            UrlPattern = desired.UrlPattern,
            Enabled = found.Enabled,
        };
    }

    private static Regex? ValidateInput(NuGetSourceProperties desired)
    {
        if (string.IsNullOrWhiteSpace(desired.Name))
        {
            throw new DscResourceInputException("Property 'name' is required and cannot be empty.");
        }

        if (string.IsNullOrEmpty(desired.UrlPattern))
        {
            return null;
        }

        try
        {
            return new Regex(desired.UrlPattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2));
        }
        catch (ArgumentException ex)
        {
            throw new DscResourceInputException(
                $"Property 'urlPattern' is not a valid regular expression: {ex.Message}",
                ex);
        }
    }

    [GeneratedRegex(@"^\s*\d+\.\s+(.+?)\s+\[(Enabled|Disabled)\]\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex SourceHeaderRegex();

    [GeneratedRegex(@"^\s+\S")]
    private static partial Regex IndentedLineRegex();
}