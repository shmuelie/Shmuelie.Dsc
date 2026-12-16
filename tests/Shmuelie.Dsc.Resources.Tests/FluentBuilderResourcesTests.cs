using System.Text.Json;
using Shmuelie.Dsc.Json;
using Shmuelie.Dsc.Resources.Debug;
using Shmuelie.Dsc.Resources.Windows;

namespace Shmuelie.Dsc.Resources.Tests;

public sealed class FluentBuilderResourcesTests
{
    [Fact]
    public void BuildsDocumentWithStronglyTypedBuiltinResourcesAndDependencies()
    {
        DscEchoResource echo = new()
        {
            Name = "announce",
            Properties = new DscEchoProperties
            {
                Output = JsonDocument.Parse("\"starting\"").RootElement.Clone()
            }
        };

        RegistryResource registry = new()
        {
            Name = "enableLongPaths",
            Properties = new RegistryProperties
            {
                KeyPath = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem",
                ValueName = "LongPathsEnabled",
                ValueData = new RegistryDWordValueData(1)
            }
        };

        DscConfigurationDocument document = new DscConfigurationDocumentBuilder()
            .AddResource(echo, DscBuiltinResourcesJsonSerializerContext.Default.DscEchoResource, out DscResourceReference echoRef)
            .AddResource(registry, DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource, out DscResourceReference regRef, r => r
                .DependsOn(echoRef))
            .Build();

        Assert.Equal(2, document.Resources.Count);
        Assert.Equal("[resourceId('Microsoft.DSC.Debug/Echo', 'announce')]", echoRef.ToResourceIdExpression());
        Assert.Equal("[resourceId('Microsoft.Windows/Registry', 'enableLongPaths')]", regRef.ToResourceIdExpression());
        Assert.Equal([echoRef.ToResourceIdExpression()], document.Resources[1].DependsOn);

        string json = JsonSerializer.Serialize(document, DscJsonSerializerContext.Default.DscConfigurationDocument);
        DscConfigurationDocument? reparsed = JsonSerializer.Deserialize(json, DscJsonSerializerContext.Default.DscConfigurationDocument);
        Assert.Equal(document, reparsed);

        RegistryResource roundTrippedRegistry = reparsed!.Resources[1].ToResource(DscBuiltinResourcesJsonSerializerContext.Default.RegistryResource);
        Assert.Equal(registry with { DependsOn = [echoRef.ToResourceIdExpression()] }, roundTrippedRegistry);
    }
}