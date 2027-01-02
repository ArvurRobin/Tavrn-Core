namespace Tavrn.Client;

/// <summary>Why the Node did not take or hand out a file.</summary>
/// <param name="ErrorCode">A number of the error codes in error_code.proto.</param>
internal sealed record FileRefusal(int ErrorCode);
