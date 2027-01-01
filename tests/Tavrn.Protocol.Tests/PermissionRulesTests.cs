using Tavrn.Protocol.Messages;
using Xunit;

namespace Tavrn.Protocol.Tests;

/// <summary>Compares the rules with the permission list of the concept.</summary>
public sealed class PermissionRulesTests
{
    [Theory]
    [InlineData(Permission.Messages, 2, 2, 1, true)]
    [InlineData(Permission.Files, 2, 2, 1, true)]
    [InlineData(Permission.Expressions, 1, 1, 0, true)]
    [InlineData(Permission.ThreadsAndPolls, 2, 2, 0, true)]
    [InlineData(Permission.Mentions, 2, 1, 0, true)]
    [InlineData(Permission.ModerateMessages, 2, 0, 0, true)]
    [InlineData(Permission.Voice, 2, 2, 1, true)]
    [InlineData(Permission.ModerateVoice, 2, 0, 0, true)]
    [InlineData(Permission.Repositories, 2, 1, 0, false)]
    [InlineData(Permission.AddingMembers, 2, 0, 0, false)]
    [InlineData(Permission.ModerateMembers, 3, 0, 0, false)]
    [InlineData(Permission.Channels, 2, 0, 0, false)]
    [InlineData(Permission.RolesAndGroups, 2, 0, 0, false)]
    [InlineData(Permission.Bots, 2, 0, 0, false)]
    [InlineData(Permission.ServerSettings, 2, 0, 0, false)]
    [InlineData(Permission.ActionLog, 1, 0, 0, false)]
    public void Rules_OfEachPermission_FollowTheConcept(
        Permission permission,
        int highest,
        int user,
        int timeOut,
        bool isPerChannel)
    {
        Assert.Equal(highest, PermissionRules.GetHighestLevel(permission));
        Assert.Equal(user, PermissionRules.GetUserLevel(permission));
        Assert.Equal(timeOut, PermissionRules.GetTimeOutLevel(permission));
        Assert.Equal(isPerChannel, PermissionRules.CanBeSetPerChannel(permission));
        Assert.True(PermissionRules.IsKnown(permission));
    }

    [Fact]
    public void Rules_CoverExactlyThePermissionsThatExist()
    {
        Assert.Equal(PermissionRules.Count, Enum.GetValues<Permission>().Length);
        Assert.False(PermissionRules.IsKnown(Permission.Unspecified));
        Assert.False(PermissionRules.IsKnown((Permission)PermissionRules.Count));
        Assert.False(PermissionRules.CanBeSetPerChannel(Permission.Unspecified));
    }
}
