using Xunit;

namespace Tavrn.LoadGenerator.Tests;

public sealed class ChatLoadTests
{
    [Fact]
    public async Task Run_AgainstWorkingServer_ReceivesEveryMessageEverywhere()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using RelayServer server = await RelayServer.StartAsync(losesMessages: false, cancellationToken);
        var options = new LoadOptions(server.Address, 20, 100, TimeSpan.FromSeconds(1), Environment.ProcessId);

        LoadResult result = await new ChatLoad(options).RunAsync(cancellationToken);

        Assert.Equal(100, result.Sent);
        Assert.Equal(2_000, result.Received);
        Assert.True(result.IsComplete);
        Assert.True(result.TypicalDelay > TimeSpan.Zero);
        Assert.True(result.SlowestInHundred >= result.TypicalDelay);
        Assert.True(result.Usage?.MemoryMegabytes > 0);
    }

    [Fact]
    public async Task Run_AgainstServerThatLosesMessages_SaysSo()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using RelayServer server = await RelayServer.StartAsync(losesMessages: true, cancellationToken);
        var options = new LoadOptions(server.Address, 2, 10, TimeSpan.FromSeconds(1), ProcessId: null);

        LoadResult result = await new ChatLoad(options).RunAsync(cancellationToken);

        Assert.Equal(0, result.Received);
        Assert.False(result.IsComplete);
    }
}
