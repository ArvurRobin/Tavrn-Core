using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tavrn.Client;

/// <summary>The JSON of the web requests for files.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FileRefusal))]
[JsonSerializable(typeof(ExportServerRequest))]
internal sealed partial class FileFormat : JsonSerializerContext;
