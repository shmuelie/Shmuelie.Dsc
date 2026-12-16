using System.Text.Json;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.ExportMatcher.Matching;

/// <summary>
/// Normalized leaf resource extracted from a resolved or exported configuration document.
/// </summary>
/// <param name="Type">The fully qualified DSC resource type name.</param>
/// <param name="Name">The resource instance name, if present.</param>
/// <param name="Ancestors">Ordered enclosing Group/Assertion/Include names from outermost to innermost.</param>
/// <param name="State">The desired properties or observed <c>actualState</c> JSON value.</param>
/// <param name="JsonPath">The original JSONPath of the extracted node.</param>
internal sealed record ExtractedResource(
    string Type,
    string? Name,
    IReadOnlyList<string> Ancestors,
    JsonElement State,
    string JsonPath);

/// <summary>
/// Extracts comparable leaf resources from resolved and exported <see cref="DscConfigurationDocumentBase"/> trees.
/// </summary>
internal static class DscResourceExtractor
{
    /// <summary>
    /// Extracts non-wrapper leaf resources and desired properties from <paramref name="resolve"/>.
    /// </summary>
    /// <param name="resolve">The resolved configuration document.</param>
    /// <returns>The extracted leaf resources.</returns>
    internal static IReadOnlyList<ExtractedResource> ExtractResolveResources(DscConfigurationDocumentBase resolve)
    {
        List<ExtractedResource> resources = [];
        WalkResolve(resolve.GetResources(), "$", [], resources);
        return resources;
    }

    /// <summary>
    /// Extracts observed leaf resources from Include export wrappers or direct resource entries in <paramref name="export"/>.
    /// </summary>
    /// <param name="export">The exported configuration document.</param>
    /// <returns>The extracted leaf resources.</returns>
    internal static IReadOnlyList<ExtractedResource> ExtractExportResources(DscConfigurationDocumentBase export)
    {
        List<ExtractedResource> resources = [];
        WalkExport(export.GetResources(), "$", [], resources);
        return resources;
    }

    private static void WalkResolve(
        IReadOnlyList<DscConfigurationResourceBase> items,
        string docPath,
        List<string> ancestors,
        List<ExtractedResource> output)
    {
        for (int i = 0; i < items.Count; i++)
        {
            DscConfigurationResourceBase resource = items[i];
            string path = $"{docPath}.resources[{i}]";
            JsonElement? resourceProperties = resource.GetProperties();

            if (!IsWrapperType(resource.Type))
            {
                output.Add(new ExtractedResource(
                    resource.Type,
                    resource.Name,
                    ancestors.ToArray(),
                    resourceProperties ?? default,
                    path));
            }

            bool pushed = PushName(ancestors, resource.Name);
            IReadOnlyList<DscConfigurationResourceBase>? childResources = resource.GetResources();
            if (childResources is not null)
            {
                WalkResolve(childResources, path, ancestors, output);
            }

            if (IsWrapperType(resource.Type)
                && resourceProperties is { ValueKind: JsonValueKind.Object } props
                && props.TryGetProperty("$schema", out _)
                && props.TryGetProperty("resources", out _))
            {
                DscConfigurationDocument? nested = JsonSerializer.Deserialize(
                    props,
                    DscJsonSerializerContext.Default.DscConfigurationDocument);
                if (nested is not null)
                {
                    WalkResolve(nested.GetResources(), $"{path}.properties", ancestors, output);
                }
            }

            if (pushed)
            {
                ancestors.RemoveAt(ancestors.Count - 1);
            }
        }
    }

    private static void WalkExport(
        IReadOnlyList<DscConfigurationResourceBase> items,
        string docPath,
        List<string> ancestors,
        List<ExtractedResource> output)
    {
        for (int i = 0; i < items.Count; i++)
        {
            DscConfigurationResourceBase resource = items[i];
            string path = $"{docPath}.resources[{i}]";
            JsonElement? resourceProperties = resource.GetProperties();

            if (IsWrapperType(resource.Type)
                && resourceProperties is { ValueKind: JsonValueKind.Object } props)
            {
                if (IsResourceResult(props))
                {
                    DscResourceResult<DscGetResponse>? exported = JsonSerializer.Deserialize(
                        props,
                        DscJsonSerializerContext.Default.DscResourceResultDscGetResponse);
                    if (exported is not null)
                    {
                        List<string> resultAncestors = [.. ancestors];
                        bool pushedOuter = PushName(resultAncestors, resource.Name);
                        WalkExportedResult(exported, $"{path}.properties", resultAncestors, output);
                        if (pushedOuter)
                        {
                            resultAncestors.RemoveAt(resultAncestors.Count - 1);
                        }
                    }

                    continue;
                }

                if (props.TryGetProperty("$schema", out _) && props.TryGetProperty("resources", out _))
                {
                    DscConfigurationDocument? nested = JsonSerializer.Deserialize(
                        props,
                        DscJsonSerializerContext.Default.DscConfigurationDocument);
                    if (nested is not null)
                    {
                        bool pushed = PushName(ancestors, resource.Name);
                        WalkExport(nested.GetResources(), $"{path}.properties", ancestors, output);
                        if (pushed)
                        {
                            ancestors.RemoveAt(ancestors.Count - 1);
                        }
                    }

                    continue;
                }
            }

            if (!IsWrapperType(resource.Type))
            {
                output.Add(new ExtractedResource(
                    resource.Type,
                    resource.Name,
                    ancestors.ToArray(),
                    resourceProperties ?? default,
                    path));
            }

            bool pushedResource = PushName(ancestors, resource.Name);
            IReadOnlyList<DscConfigurationResourceBase>? childResources = resource.GetResources();
            if (childResources is not null)
            {
                WalkExport(childResources, path, ancestors, output);
            }

            if (pushedResource)
            {
                ancestors.RemoveAt(ancestors.Count - 1);
            }
        }
    }

    private static void WalkExportedResult(
        DscResourceResult<DscGetResponse> result,
        string resultPath,
        List<string> ancestors,
        List<ExtractedResource> output)
    {
        if (result.Result is DscLeafResult<DscGetResponse> leaf)
        {
            JsonElement actualState = leaf.Response.ActualState;
            if (IsWrapperType(result.Type))
            {
                bool pushed = PushName(ancestors, result.Name);
                string statePath = $"{resultPath}.result.actualState";
                if (IsResourceResult(actualState))
                {
                    DscResourceResult<DscGetResponse>? included = JsonSerializer.Deserialize(
                        actualState,
                        DscJsonSerializerContext.Default.DscResourceResultDscGetResponse);
                    if (included is not null)
                    {
                        WalkExportedResult(included, statePath, ancestors, output);
                    }
                }
                else if (actualState.ValueKind == JsonValueKind.Array && actualState.EnumerateArray().All(IsResourceResult))
                {
                    int index = 0;
                    foreach (JsonElement item in actualState.EnumerateArray())
                    {
                        DscResourceResult<DscGetResponse>? included = JsonSerializer.Deserialize(
                            item,
                            DscJsonSerializerContext.Default.DscResourceResultDscGetResponse);
                        if (included is not null)
                        {
                            WalkExportedResult(included, $"{statePath}[{index}]", ancestors, output);
                        }

                        index++;
                    }
                }

                if (pushed)
                {
                    ancestors.RemoveAt(ancestors.Count - 1);
                }

                return;
            }

            output.Add(new ExtractedResource(
                result.Type,
                result.Name,
                ancestors.ToArray(),
                actualState,
                resultPath));
            return;
        }

        if (result.Result is DscChildResults<DscGetResponse> children)
        {
            bool pushed = PushName(ancestors, result.Name);
            for (int i = 0; i < children.Results.Count; i++)
            {
                WalkExportedResult(children.Results[i], $"{resultPath}.result[{i}]", ancestors, output);
            }

            if (pushed)
            {
                ancestors.RemoveAt(ancestors.Count - 1);
            }
        }
    }

    private static bool PushName(List<string> ancestors, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        ancestors.Add(name);
        return true;
    }

    private static bool IsResourceResult(JsonElement value)
        => value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("name", out _)
            && value.TryGetProperty("type", out _)
            && value.TryGetProperty("result", out _);

    private static bool IsWrapperType(string type)
        => type is "Microsoft.DSC/Group" or "Microsoft.DSC/Assertion" or "Microsoft.DSC/Include";
}