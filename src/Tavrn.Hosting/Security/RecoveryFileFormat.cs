using System.Text.Json.Serialization;

namespace Tavrn.Hosting.Security;

/// <summary>
/// How a recovery file is read and written. The code for it is generated while building, which the native programs
/// need.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    // A file with a missing or empty part is refused while reading, instead of causing an error later.
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true)]
[JsonSerializable(typeof(RecoveryFileEnvelope))]
[JsonSerializable(typeof(RecoveryFileContent))]
internal sealed partial class RecoveryFileFormat : JsonSerializerContext;
