using Tavrn.Protocol.Messages;
using Xunit;

namespace Tavrn.Protocol.Tests;

public sealed class NotificationRulesTests
{
    private const ulong Now = 1000;

    [Theory]
    [InlineData(NotificationLevel.Unspecified, NotificationLevel.Unspecified, true, true)]
    [InlineData(NotificationLevel.Mentions, NotificationLevel.Unspecified, false, true)]
    [InlineData(NotificationLevel.Nothing, NotificationLevel.Unspecified, false, false)]
    [InlineData(NotificationLevel.Nothing, NotificationLevel.Everything, true, true)]
    [InlineData(NotificationLevel.Everything, NotificationLevel.Mentions, false, true)]
    public void Level_OfTheChannelComesBeforeThatOfTheServer(
        NotificationLevel server,
        NotificationLevel channel,
        bool notifies,
        bool notifiesOfMentions)
    {
        NotificationSetting[] settings = [new() { Level = server }, new() { ChannelId = 5, Level = channel }];

        Assert.Equal(notifies, NotificationRules.ShouldNotify(settings, 5, isMentioned: false, Now));
        Assert.Equal(notifiesOfMentions, NotificationRules.ShouldNotify(settings, 5, isMentioned: true, Now));
    }

    [Theory]
    [InlineData(0, Now + 1, false)]
    [InlineData(5, Now + 1, false)]
    [InlineData(5, (ulong)NotificationRules.Forever, false)]
    [InlineData(5, Now, true)]
    [InlineData(6, Now + 1, true)]
    public void Mute_AppliesUntilItsEndAndToItsPlace(ulong channel, ulong until, bool notifies)
    {
        NotificationSetting[] settings = [new() { ChannelId = channel, MutedUntilMs = until }];

        Assert.Equal(notifies, NotificationRules.ShouldNotify(settings, 5, isMentioned: true, Now));
    }

    [Fact]
    public void WithoutSettings_EverythingNotifies()
    {
        Assert.True(NotificationRules.ShouldNotify([], 5, isMentioned: false, Now));
    }
}
