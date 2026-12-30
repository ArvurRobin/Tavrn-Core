using System.Text;
using System.Text.Json.Nodes;
using Tavrn.Hosting.Security;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class RecoveryFileTests : IDisposable
{
    private const string Password = "correct horse battery staple äöü";

    private readonly TestClock _clock = new();
    private readonly RecoveryKeys _keys = new(SigningKey.Create(), [Secret.CreateRandom(32), Secret.CreateRandom(32)]);

    public void Dispose()
    {
        _keys.Dispose();
    }

    [Fact]
    public void TryOpen_WithTheRightPassword_ReturnsAllKeysInOrder()
    {
        byte[] file = RecoveryFile.Create(_keys, Password, _clock);

        RecoveryFileProblem problem = RecoveryFile.TryOpen(file, Password, out RecoveryKeys? opened);

        Assert.Equal(RecoveryFileProblem.None, problem);
        Assert.NotNull(opened);
        Assert.Equal(_keys.ProgramKey.PublicKey.ToArray(), opened.ProgramKey.PublicKey.ToArray());
        Assert.Equal(_keys.BackupKeys.Select(ToText), opened.BackupKeys.Select(ToText));
        opened.Dispose();
    }

    [Fact]
    public void TryOpen_WithAWrongPassword_IsRefused()
    {
        byte[] file = RecoveryFile.Create(_keys, Password, _clock);

        RecoveryFileProblem problem = RecoveryFile.TryOpen(file, Password + "x", out RecoveryKeys? opened);

        Assert.Equal(RecoveryFileProblem.WrongPasswordOrChanged, problem);
        Assert.Null(opened);
    }

    [Theory]
    [InlineData("content")]
    [InlineData("salt")]
    [InlineData("nonce")]
    [InlineData("tag")]
    [InlineData("createdAt")]
    public void TryOpen_AfterAnyPartWasChanged_IsRefused(string part)
    {
        JsonObject file = CreateAsJson();
        file[part] = part == "createdAt" ? "2030-01-01T00:00:00+00:00" : FlipFirstBit((string)file[part]!);

        Assert.Equal(RecoveryFileProblem.WrongPasswordOrChanged, TryOpen(file.ToJsonString()));
    }

    [Theory]
    [InlineData("salt")]
    [InlineData("nonce")]
    [InlineData("tag")]
    [InlineData("content")]
    public void TryOpen_WithAMissingEmptyOrShortPart_IsRefused(string part)
    {
        JsonObject missing = CreateAsJson();
        missing.Remove(part);
        JsonObject empty = CreateAsJson();
        empty[part] = null;
        JsonObject shortened = CreateAsJson();
        shortened[part] = "AAAA";

        Assert.Equal(RecoveryFileProblem.NotARecoveryFile, TryOpen(missing.ToJsonString()));
        Assert.Equal(RecoveryFileProblem.NotARecoveryFile, TryOpen(empty.ToJsonString()));
        Assert.NotEqual(RecoveryFileProblem.None, TryOpen(shortened.ToJsonString()));
    }

    [Fact]
    public void TryOpen_OfAFileFromANewerVersion_SaysSo()
    {
        JsonObject file = CreateAsJson();
        file["version"] = 2;

        Assert.Equal(RecoveryFileProblem.MadeByNewerVersion, TryOpen(file.ToJsonString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("a holiday picture")]
    public void TryOpen_OfAnotherFile_IsRefused(string content)
    {
        Assert.Equal(RecoveryFileProblem.NotARecoveryFile, TryOpen(content));
    }

    [Fact]
    public void TryOpen_OfAHugeFile_IsRefused()
    {
        Assert.Equal(RecoveryFileProblem.NotARecoveryFile, TryOpen(new string(' ', 100_000)));
    }

    [Fact]
    public void Create_ShowsWhenItWasMadeAndIsDifferentEachTime()
    {
        JsonObject first = CreateAsJson();
        JsonObject second = CreateAsJson();

        Assert.Equal(_clock.Now, (DateTimeOffset)first["createdAt"]!);
        Assert.NotEqual((string)first["salt"]!, (string)second["salt"]!);
        Assert.NotEqual((string)first["nonce"]!, (string)second["nonce"]!);
        Assert.NotEqual((string)first["content"]!, (string)second["content"]!);
    }

    private static RecoveryFileProblem TryOpen(string content)
    {
        RecoveryFileProblem problem = RecoveryFile.TryOpen(
            Encoding.UTF8.GetBytes(content),
            Password,
            out RecoveryKeys? opened);

        opened?.Dispose();
        return problem;
    }

    private JsonObject CreateAsJson()
    {
        return JsonNode.Parse(RecoveryFile.Create(_keys, Password, _clock))!.AsObject();
    }

    private static string FlipFirstBit(string base64)
    {
        byte[] bytes = Convert.FromBase64String(base64);
        bytes[0] ^= 1;
        return Convert.ToBase64String(bytes);
    }

    private static string ToText(Secret secret)
    {
        return Convert.ToHexString(secret.Bytes);
    }
}
