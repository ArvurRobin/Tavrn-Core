namespace Tavrn.Hosting.Security;

/// <summary>The recovery file as it is stored. Everybody can read this part, so it holds nothing private.</summary>
/// <param name="About">Tells a person who finds the file years later what it is.</param>
/// <param name="Version">Says how the file is encrypted.</param>
/// <param name="CreatedAt">Tells which of several files is the newest. Older ones may hold an outdated key.</param>
/// <param name="Salt">Random. Makes the same password lead to another key in every file.</param>
/// <param name="Nonce">Random. The encryption needs a new one each time.</param>
/// <param name="Content">The encrypted keys.</param>
/// <param name="Tag">Shows whether the password is right and the file unchanged.</param>
internal sealed record RecoveryFileEnvelope(
    string About,
    int Version,
    DateTimeOffset CreatedAt,
    byte[] Salt,
    byte[] Nonce,
    byte[] Content,
    byte[] Tag);
