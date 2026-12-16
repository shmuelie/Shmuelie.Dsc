using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Resources.Tests;

public sealed class RegistryResourceTests
{
    private static readonly JsonSerializerOptions CombinedOptions = new()
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(
            DscBuiltinResourcesJsonSerializerContext.Default,
            DscJsonSerializerContext.Default)
    };

    [Fact]
    public void AllRegistryValueDataVariantsRoundTrip()
    {
        RegistryValueData[] variants =
        [
            new RegistryNoneValueData(),
            new RegistryStringValueData("hello"),
            new RegistryExpandStringValueData(@"%SystemRoot%\System32"),
            new RegistryMultiStringValueData(["alpha", "beta"]),
            new RegistryBinaryValueData([0x01, 0x0A, 0xFF]),
            new RegistryDWordValueData(1),
            new RegistryQWordValueData(0x0102030405060708UL)
        ];

        string[] expectedSubstrings =
        [
            "\"None\"",
            "{\"String\":\"hello\"}",
            "{\"ExpandString\":\"%SystemRoot%\\\\System32\"}",
            "{\"MultiString\":[\"alpha\",\"beta\"]}",
            "{\"Binary\":[1,10,255]}",
            "{\"DWord\":1}",
            "{\"QWord\":72623859790382856}"
        ];

        for (int i = 0; i < variants.Length; i++)
        {
            RegistryResource resource = new()
            {
                Name = $"reg{i}",
                Properties = new RegistryProperties
                {
                    KeyPath = @"HKCU\Software\HyperloopTest",
                    ValueName = $"Val{i}",
                    ValueData = variants[i],
                    RegistryFilePath = i == 0 ? @"C:\temp\user.dat" : null,
                    Exist = true,
                    ResourceMetadata = new RegistryWhatIfMetadata { WhatIf = ["Would write value"] }
                }
            };

            string json = JsonSerializer.Serialize(resource, CombinedOptions);
            Assert.Contains(expectedSubstrings[i], json, StringComparison.Ordinal);

            RegistryResource? parsed = JsonSerializer.Deserialize(json, DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource);
            Assert.NotNull(parsed);
            Assert.Equal(resource, parsed);
            Assert.True(resource == parsed);
            Assert.Equal(resource.GetHashCode(), parsed.GetHashCode());
        }
    }

    [Theory]
    [InlineData("""{"valueData":"InvalidString"}""")]
    [InlineData("""{"valueData":{}}""")]
    [InlineData("""{"valueData":{"String":"a","DWord":1}}""")]
    [InlineData("""{"valueData":{"Unknown":1}}""")]
    [InlineData("""{"valueData":123}""")]
    [InlineData("""{"valueData":{"DWord":"abc"}}""")]
    [InlineData("""{"valueData":{"DWord":null}}""")]
    [InlineData("""{"valueData":{"DWord":-1}}""")]
    [InlineData("""{"valueData":{"DWord":1.5}}""")]
    [InlineData("""{"valueData":{"DWord":4294967296}}""")]
    [InlineData("""{"valueData":{"QWord":"abc"}}""")]
    [InlineData("""{"valueData":{"QWord":null}}""")]
    [InlineData("""{"valueData":{"QWord":-1}}""")]
    [InlineData("""{"valueData":{"QWord":1.5}}""")]
    [InlineData("""{"valueData":{"QWord":18446744073709551616}}""")]
    public void InvalidRegistryValueDataPayloadsThrowJsonException(string json)
    {
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize(json, DscBuiltinResourcesJsonSerializerContext.Default.RegistryProperties));
    }
}