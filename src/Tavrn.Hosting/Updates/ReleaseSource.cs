using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Tavrn.Hosting.Updates;

/// <summary>Asks an address for the newest version and downloads it. It says nothing about itself there.</summary>
public sealed class ReleaseSource : IDisposable
{
    /// <summary>The file that describes the newest version.</summary>
    public const string ManifestName = "release.json";

    /// <summary>The file with its signature.</summary>
    public const string SignatureName = "release.json.sig";

    private const int LargestManifestBytes = 1024 * 1024;
    private const int LargestSignatureBytes = 1024;
    private const int BufferBytes = 64 * 1024;

    private static readonly TimeSpan s_answerLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_downloadLimit = TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly ReleaseTrust _trust;

    /// <param name="address">The folder on the internet in which the files lie. It ends with "/".</param>
    /// <param name="trust">Decides whose releases are accepted.</param>
    public ReleaseSource(Uri address, ReleaseTrust trust)
    {
        _trust = trust;

        // Follows addresses that lead somewhere else, as GitHub does, but never from HTTPS to HTTP.
        _http = new HttpClient(new SocketsHttpHandler { UseCookies = false })
        {
            BaseAddress = address,
            Timeout = s_answerLimit,
        };
        _http.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
    }

    /// <summary>Returns the newest version, or why there is none.</summary>
    public async Task<(Release? Release, ReleaseProblem Problem)> FindNewestAsync(CancellationToken cancellationToken)
    {
        byte[]? manifest = await ReadAsync(ManifestName, LargestManifestBytes, cancellationToken);
        byte[]? signature = manifest is null
            ? null
            : await ReadAsync(SignatureName, LargestSignatureBytes, cancellationToken);
        if (manifest is null || signature is null)
        {
            return (null, ReleaseProblem.Unreachable);
        }

        ReleaseProblem problem = _trust.Check(manifest, signature, out Release? release);
        return (release, problem);
    }

    /// <summary>Downloads a package, and accepts only exactly the file that the release describes.</summary>
    /// <param name="package">What to download.</param>
    /// <param name="path">Where the file goes. After a problem, the caller deletes it.</param>
    /// <param name="cancellationToken">Gives up.</param>
    /// <exception cref="IOException">The file cannot be written, for example because the disk is full.</exception>
    public async Task<ReleaseProblem> DownloadAsync(
        ReleasePackage package,
        string path,
        CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(s_downloadLimit);
        await using FileStream file = File.Create(path);
        try
        {
            using HttpResponseMessage answer = await _http.GetAsync(
                package.File,
                HttpCompletionOption.ResponseHeadersRead,
                limit.Token);
            if (!answer.IsSuccessStatusCode)
            {
                return ReleaseProblem.Unreachable;
            }

            await using Stream content = await answer.Content.ReadAsStreamAsync(limit.Token);
            return await CopyAsync(content, file, package, limit.Token)
                ? ReleaseProblem.None
                : ReleaseProblem.DamagedDownload;
        }
        catch (Exception error) when (IsNetworkError(error, cancellationToken))
        {
            return ReleaseProblem.Unreachable;
        }
    }

    /// <summary>Closes the connections.</summary>
    public void Dispose()
    {
        _http.Dispose();
    }

    private static async Task<bool> CopyAsync(
        Stream content,
        FileStream file,
        ReleasePackage package,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[BufferBytes];
        long size = 0;
        while (true)
        {
            int length = await ReadPartAsync(content, buffer, cancellationToken);
            if (length == 0)
            {
                return size == package.SizeBytes
                    && Convert.ToHexStringLower(hash.GetHashAndReset()) == package.Sha256;
            }

            // Stops early, so that a wrong address cannot fill the disk.
            size += length;
            if (size > package.SizeBytes)
            {
                return false;
            }

            hash.AppendData(buffer, 0, length);
            await file.WriteAsync(buffer.AsMemory(0, length), cancellationToken);
        }
    }

    /// <summary>A connection that breaks is the network's fault, and not that of the disk.</summary>
    private static async Task<int> ReadPartAsync(Stream content, byte[] buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await content.ReadAsync(buffer, cancellationToken);
        }
        catch (IOException error)
        {
            throw new HttpRequestException(HttpRequestError.ResponseEnded, error.Message, error);
        }
    }

    private static bool IsNetworkError(Exception error, CancellationToken cancellationToken)
    {
        return error is HttpRequestException
            || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested);
    }

    /// <summary>Reads a small file, or returns nothing if that is not possible.</summary>
    private async Task<byte[]?> ReadAsync(string name, int largestBytes, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(s_answerLimit);
        try
        {
            using HttpResponseMessage answer = await _http.GetAsync(
                name,
                HttpCompletionOption.ResponseHeadersRead,
                limit.Token);
            if (!answer.IsSuccessStatusCode)
            {
                return null;
            }

            await using Stream content = await answer.Content.ReadAsStreamAsync(limit.Token);
            byte[] buffer = new byte[largestBytes + 1];
            int length = await content.ReadAtLeastAsync(buffer, buffer.Length, false, limit.Token);
            return length <= largestBytes ? buffer[..length] : null;
        }
        catch (Exception error) when (error is IOException || IsNetworkError(error, cancellationToken))
        {
            return null;
        }
    }
}
