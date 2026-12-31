using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tavrn.Client;

/// <summary>The JSON of the login. The code for it is generated while building, which native programs need.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(LoginAnswer))]
internal sealed partial class LoginFormat : JsonSerializerContext;
