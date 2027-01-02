using System.Text.Json.Nodes;
using Shmuelie.Dsc.Hosting;

namespace Shmuelie.Dsc.Settings.Tests;

public sealed class JsonSettingsPatcherTests
{
    [Fact]
    public void ManagedArraysReplaceWhileUnmanagedArraysKeepTheirContents()
    {
        JsonObject before = JsonNode.Parse("""{"items":[1,2],"sibling":[{"keep":true}]}""")!.AsObject();
        JsonObject after = JsonSettingsPatcher.Patch(before, new SettingsProperties { Items = [2, 1] },
            SettingsJsonContext.Default.SettingsProperties, new HashSet<string> { "items" });
        Assert.Equal([2, 1], after["items"]!.AsArray().Select(item => item!.GetValue<int>()));
        Assert.True(after["sibling"]![0]!["keep"]!.GetValue<bool>());
        Assert.Equal(["items"], JsonSettingsPatcher.GetDifferingProperties(before, after));
        Assert.Equal(1, before["items"]![0]!.GetValue<int>());
    }

    [Fact]
    public void PatchPreservesUnmanagedRootAndNestedSiblingKeysWithoutMutatingInput()
    {
        JsonObject before = JsonNode.Parse("""{"theme":"dark","unmanaged":42,"nested":{"enabled":false,"sibling":"keep"}}""")!.AsObject();
        JsonObject after = JsonSettingsPatcher.Patch(before,
            new SettingsProperties { Nested = new NestedProperties { Enabled = true } },
            SettingsJsonContext.Default.SettingsProperties, new HashSet<string> { "nested" });
        Assert.Equal(42, after["unmanaged"]!.GetValue<int>());
        Assert.Equal("dark", after["theme"]!.GetValue<string>());
        Assert.Equal("keep", after["nested"]!["sibling"]!.GetValue<string>());
        Assert.True(after["nested"]!["enabled"]!.GetValue<bool>());
        Assert.False(before["nested"]!["enabled"]!.GetValue<bool>());
        Assert.Equal(["nested"], JsonSettingsPatcher.GetDifferingProperties(before, after));
    }

    [Fact]
    public void OmittedNamesPreserveValuesButExplicitNullAndDefaultResetThem()
    {
        JsonObject before = JsonNode.Parse("""{"theme":"dark","count":8}""")!.AsObject();
        SettingsProperties desired = new();
        JsonObject omitted = JsonSettingsPatcher.Patch(before, desired, SettingsJsonContext.Default.SettingsProperties, new HashSet<string>());
        Assert.True(DscFileUtilities.JsonNodeDeepEquals(before, omitted));
        JsonObject reset = JsonSettingsPatcher.Patch(before, desired, SettingsJsonContext.Default.SettingsProperties,
            new HashSet<string> { "theme", "count" });
        Assert.True(reset.ContainsKey("theme"));
        Assert.Null(reset["theme"]);
        Assert.Equal(0, reset["count"]!.GetValue<int>());
        Assert.Equal(["count", "theme"], JsonSettingsPatcher.GetDifferingProperties(before, reset));
    }

    [Fact]
    public void CanonicalDiffIgnoresObjectOrderAndEquivalentNumbersButDistinguishesMissingNull()
    {
        JsonObject before = JsonNode.Parse("""{"a":{"x":1,"y":true},"n":1.0}""")!.AsObject();
        JsonObject after = JsonNode.Parse("""{"n":1,"a":{"y":true,"x":1},"reset":null}""")!.AsObject();
        Assert.Equal(["reset"], JsonSettingsPatcher.GetDifferingProperties(before, after));
        Assert.Equal(["reset"], JsonSettingsPatcher.GetDifferingProperties(after, before));
    }

    [Fact]
    public void UnknownAndIgnoredSuppliedNamesAreNotManaged()
    {
        JsonObject before = JsonNode.Parse("""{"ignored":"keep","unknown":true}""")!.AsObject();
        JsonObject after = JsonSettingsPatcher.Patch(before, new SettingsProperties { Ignored = "change" },
            SettingsJsonContext.Default.SettingsProperties, new HashSet<string> { "ignored", "unknown" });
        Assert.True(DscFileUtilities.JsonNodeDeepEquals(before, after));
    }

    [Fact]
    public void NoExplicitNameSetUsesSerializedProjectionOnly()
    {
        JsonObject before = JsonNode.Parse("""{"theme":"dark","count":5}""")!.AsObject();
        JsonObject after = JsonSettingsPatcher.Patch(before, new SettingsProperties { Theme = "light" },
            SettingsJsonContext.Default.SettingsProperties);
        Assert.Equal("light", after["theme"]!.GetValue<string>());
        Assert.Equal(5, after["count"]!.GetValue<int>());
    }

    [Fact]
    public void ExplicitObjectNullReplacesRatherThanMerges()
    {
        JsonObject before = JsonNode.Parse("""{"nested":{"enabled":true,"sibling":7}}""")!.AsObject();
        JsonObject after = JsonSettingsPatcher.Patch(before, new SettingsProperties(),
            SettingsJsonContext.Default.SettingsProperties, new HashSet<string> { "nested" });
        Assert.True(after.ContainsKey("nested"));
        Assert.Null(after["nested"]);
        Assert.NotNull(before["nested"]);
    }
}