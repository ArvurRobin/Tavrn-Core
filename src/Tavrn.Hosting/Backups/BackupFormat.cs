using System.Text.Json.Serialization;

namespace Tavrn.Hosting.Backups;

/// <summary>How the manifest is written. The code for it is generated while building.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(BackupManifest))]
internal sealed partial class BackupFormat : JsonSerializerContext;
