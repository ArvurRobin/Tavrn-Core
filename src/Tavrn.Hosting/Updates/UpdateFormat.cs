using System.Text.Json.Serialization;

namespace Tavrn.Hosting.Updates;

/// <summary>How release.json and the state of updates are written. Building generates the code for it.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true)]
[JsonSerializable(typeof(ReleaseManifest))]
[JsonSerializable(typeof(UpdateState))]
internal sealed partial class UpdateFormat : JsonSerializerContext;
