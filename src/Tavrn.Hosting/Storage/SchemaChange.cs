namespace Tavrn.Hosting.Storage;

/// <summary>
/// One numbered step that changes the structure of the database, for example by adding a table. Changes only
/// go forward. Going back means restoring the backup made before the update.
/// </summary>
/// <param name="Number">Changes are applied in the order of their numbers, starting with 1 and without gaps.</param>
/// <param name="Name">Says what the change does, for example "create_accounts".</param>
/// <param name="Sql">The statements to run.</param>
public sealed record SchemaChange(int Number, string Name, string Sql);
