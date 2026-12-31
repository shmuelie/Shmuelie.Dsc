using System.Text.Json;
using System.Text.Json.Serialization;
using Shmuelie.Dsc.Json;

namespace Shmuelie.Dsc.Resources.Shmuelie.Python;

/// <summary>
/// Source-generated <see cref="JsonSerializerContext"/> providing reflection-free serialization and deserialization
/// metadata for <c>Shmuelie.Dsc.Python</c> DSC resource types.
/// </summary>
[JsonSourceGenerationOptions(
    AllowTrailingCommas = false,
    ReadCommentHandling = JsonCommentHandling.Disallow,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(PythonRuntimeResource))]
[JsonSerializable(typeof(PythonRuntimeProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PythonRuntimeResource>))]
[JsonSerializable(typeof(UvToolResource))]
[JsonSerializable(typeof(UvToolProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<UvToolResource>))]
[JsonSerializable(typeof(UvToolListResource))]
[JsonSerializable(typeof(UvToolListProperties))]
[JsonSerializable(typeof(UvToolListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<UvToolListResource>))]
[JsonSerializable(typeof(PipPackageResource))]
[JsonSerializable(typeof(PipPackageProperties))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PipPackageResource>))]
[JsonSerializable(typeof(PipPackageListResource))]
[JsonSerializable(typeof(PipPackageListProperties))]
[JsonSerializable(typeof(PipPackageListEntry))]
[JsonSerializable(typeof(DscTypedConfigurationDocument<PipPackageListResource>))]
public sealed partial class ShmueliePythonResourcesJsonSerializerContext : JsonSerializerContext;
