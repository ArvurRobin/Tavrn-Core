using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tavrn.Hosting.Tests.Settings;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = JsonCommentHandling.Skip,
    WriteIndented = true)]
[JsonSerializable(typeof(ExampleSettings))]
internal sealed partial class ExampleSettingsFormat : JsonSerializerContext;
