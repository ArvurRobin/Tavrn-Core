using Tavrn.Hosting.Security;
using Xunit;

namespace Tavrn.Hosting.Tests.Security;

public sealed class PasswordHasherTests : IDisposable
{
    private const string Password = "correct horse battery";

    private readonly PasswordHasher _hasher = new();

    private static CancellationToken TestEnd => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _hasher.Dispose();
    }

    [Fact]
    public async Task Matches_OnlyTheRightPassword()
    {
        byte[] stored = await _hasher.HashAsync(Password, TestEnd);

        Assert.True(await _hasher.MatchesAsync(Password, stored, TestEnd));
        Assert.False(await _hasher.MatchesAsync(Password + " ", stored, TestEnd));
        Assert.False(await _hasher.MatchesAsync("", stored, TestEnd));
        Assert.False(await _hasher.MatchesAsync(Password, stored: null, TestEnd));
    }

    [Fact]
    public async Task Hash_OfTheSamePassword_IsDifferentEachTime()
    {
        byte[] first = await _hasher.HashAsync(Password, TestEnd);
        byte[] second = await _hasher.HashAsync(Password, TestEnd);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task Matches_WithSomethingElseThanAStoredPassword_Fails()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _hasher.MatchesAsync(Password, [], TestEnd));
        await Assert.ThrowsAsync<ArgumentException>(() => _hasher.MatchesAsync(Password, [1, 2, 3], TestEnd));
        await Assert.ThrowsAsync<ArgumentException>(() => _hasher.MatchesAsync(Password, new byte[49], TestEnd));
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(256, true)]
    [InlineData(257, false)]
    public void PasswordRules_LookOnlyAtTheLength(int length, bool isAllowed)
    {
        Assert.Equal(isAllowed, PasswordRules.Allows(new string('a', length)));
    }
}
