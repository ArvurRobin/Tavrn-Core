using Tavrn.Hosting.Storage;
using Xunit;

namespace Tavrn.Hosting.Tests.Storage;

public sealed class SchemaChangesTests
{
    [Fact]
    public void FromAssembly_ReadsTheBuiltInFilesInOrder()
    {
        IReadOnlyList<SchemaChange> changes = SchemaChanges.FromAssembly(typeof(SchemaChangesTests).Assembly);

        Assert.Equal([1, 2], changes.Select(change => change.Number));
        Assert.Equal(["create_examples", "add_example_name"], changes.Select(change => change.Name));
        Assert.StartsWith("CREATE TABLE examples", changes[0].Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckNumbers_WithANumberUsedTwice_Fails()
    {
        SchemaChange[] changes = [new(1, "first", ""), new(1, "again", "")];

        Assert.Throws<InvalidOperationException>(() => SchemaChanges.CheckNumbers(changes));
    }
}
