using System.Text.Json;
using System.Text.Json.Serialization;
using BuildSmoke.Dsc;
using BuildSmoke.Dsc.ContosoExample;
using Shmuelie.Dsc.Json;

WidgetResource widget = new()
{
    Name = "demo",
    Properties = new WidgetProperties
    {
        Name = "alpha",
        Count = 7
    }
};

// Verify BOTH user-authored JsonSerializerContext referencing emitted types AND generated JsonSerializerContext
string userJson = JsonSerializer.Serialize(widget, ConsumerWidgetJsonContext.Default.WidgetResource);
WidgetResource? userParsed = JsonSerializer.Deserialize(userJson, ConsumerWidgetJsonContext.Default.WidgetResource);
if (!widget.Equals(userParsed))
{
    throw new InvalidOperationException("User-authored JsonSerializerContext round-trip failed for MSBuild-generated WidgetResource.");
}

string genJson = JsonSerializer.Serialize(widget, GeneratedWidgetJsonContext.Default.WidgetResource);
WidgetResource? genParsed = JsonSerializer.Deserialize(genJson, GeneratedWidgetJsonContext.Default.WidgetResource);
if (!widget.Equals(genParsed))
{
    throw new InvalidOperationException("Generated JsonSerializerContext round-trip failed for MSBuild-generated WidgetResource.");
}

Console.WriteLine("MSBuild ResourceGen.Build smoke passed.");

[JsonSerializable(typeof(WidgetResource))]
internal sealed partial class ConsumerWidgetJsonContext : JsonSerializerContext;
