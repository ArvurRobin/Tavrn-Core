using Tavrn.Hosting.Storage;
using Tavrn.Testing;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class DataFolderLockTests
{
    [Fact]
    public void TryTake_WhileItIsTaken_ReturnsNothing()
    {
        using var folder = new TemporaryFolder();
        var dataFolder = DataFolder.Open(folder.File("data"));

        using (DataFolderLock? first = DataFolderLock.TryTake(dataFolder))
        {
            Assert.NotNull(first);
            Assert.Null(DataFolderLock.TryTake(dataFolder));
        }

        using DataFolderLock? again = DataFolderLock.TryTake(dataFolder);
        Assert.NotNull(again);
    }
}
