using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Tavrn.Hosting.Security;

/// <summary>
/// The key pair with which a program proves who it is. The secret half never leaves the machine, except inside a
/// recovery file.
/// </summary>
/// <remarks>It uses the curve P-256, because browsers and HTTPS certificates support it as well.</remarks>
public sealed class SigningKey : IDisposable
{
    private const string CurveP256 = "1.2.840.10045.3.1.7";

    private readonly ECDsa _pair;

    private SigningKey(ECDsa pair)
    {
        _pair = pair;
        PublicKey = pair.ExportSubjectPublicKeyInfo();
    }

    /// <summary>The half that everyone may know, in the usual format (SubjectPublicKeyInfo).</summary>
    public ReadOnlyMemory<byte> PublicKey { get; }

    /// <summary>Creates a new key pair.</summary>
    public static SigningKey Create()
    {
        return new SigningKey(ECDsa.Create(ECCurve.NamedCurves.nistP256));
    }

    /// <summary>Reads a key pair that <see cref="Export"/> has written.</summary>
    /// <returns>False if the bytes are not a complete key pair of the right kind.</returns>
    public static bool TryImport(ReadOnlySpan<byte> exported, [NotNullWhen(true)] out SigningKey? key)
    {
        var pair = ECDsa.Create();
        try
        {
            pair.ImportPkcs8PrivateKey(exported, out int bytesRead);
            if (bytesRead == exported.Length && IsP256(pair))
            {
                key = new SigningKey(pair);
                return true;
            }
        }
        catch (CryptographicException)
        {
            // Not a key at all. The caller gets the same answer as for a key of the wrong kind.
        }

        pair.Dispose();
        key = null;
        return false;
    }

    /// <summary>Tells whether the owner of a key has signed exactly these bytes.</summary>
    /// <param name="publicKey">See <see cref="PublicKey"/>.</param>
    /// <param name="content">What was signed.</param>
    /// <param name="signature">What <see cref="Sign"/> has returned.</param>
    public static bool IsSignedBy(
        ReadOnlySpan<byte> publicKey,
        ReadOnlySpan<byte> content,
        ReadOnlySpan<byte> signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(publicKey, out _);
        return key.VerifyData(content, signature, HashAlgorithmName.SHA256);
    }

    /// <summary>Signs something, so that everyone with the public half can see that it is unchanged.</summary>
    public byte[] Sign(ReadOnlySpan<byte> content)
    {
        return _pair.SignData(content, HashAlgorithmName.SHA256);
    }

    /// <summary>Returns both halves in the usual format (PKCS #8), to store them.</summary>
    public Secret Export()
    {
        return new Secret(_pair.ExportPkcs8PrivateKey());
    }

    /// <summary>
    /// Creates a certificate with which the program proves in an encrypted connection that it has this key. Nobody has
    /// signed it, so only programs that know the key trust it.
    /// </summary>
    /// <param name="name">What the certificate is made out to. Whoever checks the key ignores it.</param>
    /// <param name="time">The clock, which tests replace.</param>
    public X509Certificate2 CreateCertificate(string name, TimeProvider time)
    {
        var request = new CertificateRequest($"CN={name}", _pair, HashAlgorithmName.SHA256);

        // The dates mean nothing to programs that check the key. They only have to include today.
        DateTimeOffset now = time.GetUtcNow();
        using X509Certificate2 certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));

        // Windows can only use a certificate for connections after it was written out and read in once.
        byte[] exported = certificate.Export(X509ContentType.Pkcs12);
        try
        {
            return X509CertificateLoader.LoadPkcs12(exported, password: null);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(exported);
        }
    }

    /// <summary>Always "hidden", so that the key cannot be written somewhere by accident.</summary>
    public override string ToString()
    {
        return "hidden";
    }

    /// <summary>Removes the key from memory.</summary>
    public void Dispose()
    {
        _pair.Dispose();
    }

    private static bool IsP256(ECDsa pair)
    {
        return pair.ExportParameters(includePrivateParameters: false).Curve.Oid.Value == CurveP256;
    }
}
