using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Tavrn.Protocol;
using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>
/// Sends and loads the content of files. Everything else about them, such as announcing an upload, goes through the
/// live connection, see file.proto.
/// </summary>
public static class NodeFiles
{
    // Each try that brings the file forward starts the count again.
    private const int MostFailedTries = 8;

    /// <summary>
    /// Sends the content of an announced upload. When the connection breaks, it continues where the Node has stopped.
    /// </summary>
    /// <param name="channel">The way to the Node.</param>
    /// <param name="sessionKey">From the login, see <see cref="NodeLogin"/>.</param>
    /// <param name="server">Where the upload was announced.</param>
    /// <param name="upload">The ID from the reply.</param>
    /// <param name="content">As long as announced. It stays open, and must be able to go back.</param>
    /// <param name="cancellationToken">Gives up. What has arrived stays on the Node for a day.</param>
    /// <returns>Unspecified if the file has arrived, otherwise why the Node refuses it.</returns>
    /// <exception cref="HttpRequestException">The Node stays unreachable.</exception>
    public static async Task<ErrorCode> UploadAsync(
        NodeChannel channel,
        string sessionKey,
        ServerId server,
        ulong upload,
        Stream content,
        CancellationToken cancellationToken)
    {
        string path = FileRules.PathOf(server, upload);
        long offset = 0;
        int failedTries = 0;
        while (true)
        {
            try
            {
                if (failedTries > 0)
                {
                    await Task.Delay(ReconnectWait.Choose(failedTries), cancellationToken);
                    long arrived = await ReadOffsetAsync(channel, sessionKey, path, cancellationToken);
                    failedTries = arrived > offset ? 1 : failedTries;
                    offset = arrived;
                }

                // Also if nothing is missing any more, because only this answer says that the Node has accepted it.
                return await SendAsync(channel, sessionKey, path, content, offset, cancellationToken);
            }
            catch (Exception error) when (IsTemporary(error, cancellationToken))
            {
                failedTries++;
                if (failedTries > MostFailedTries)
                {
                    throw;
                }
            }
        }
    }

    /// <summary>Loads a file of a message, or the rest of it.</summary>
    /// <param name="channel">The way to the Node.</param>
    /// <param name="sessionKey">From the login, see <see cref="NodeLogin"/>.</param>
    /// <param name="path">From <see cref="FileRules"/>.</param>
    /// <param name="target">Receives the content.</param>
    /// <param name="offset">The first byte that is still missing.</param>
    /// <param name="cancellationToken">Gives up.</param>
    /// <returns>Unspecified if everything has arrived, otherwise why the Node refuses it.</returns>
    /// <exception cref="HttpRequestException">The Node cannot be reached.</exception>
    /// <exception cref="IOException">The connection broke. The rest can be loaded from there.</exception>
    public static async Task<ErrorCode> DownloadAsync(
        NodeChannel channel,
        string sessionKey,
        string path,
        Stream target,
        long offset,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateRequest(HttpMethod.Get, path, sessionKey);
        if (offset > 0)
        {
            request.Headers.Range = new RangeHeaderValue(offset, to: null);
        }

        return await ReceiveAsync(channel, request, target, cancellationToken);
    }

    /// <summary>Replaces the own profile picture, or removes it.</summary>
    /// <param name="channel">The way to the Node.</param>
    /// <param name="sessionKey">From the login, see <see cref="NodeLogin"/>.</param>
    /// <param name="picture">The content of the file, or nothing to remove the picture.</param>
    /// <param name="cancellationToken">Gives up.</param>
    /// <returns>Unspecified if it has worked, otherwise why the Node refuses the picture.</returns>
    /// <exception cref="HttpRequestException">The Node cannot be reached.</exception>
    public static async Task<ErrorCode> SetPictureAsync(
        NodeChannel channel,
        string sessionKey,
        ReadOnlyMemory<byte>? picture,
        CancellationToken cancellationToken)
    {
        HttpMethod method = picture is null ? HttpMethod.Delete : HttpMethod.Put;
        using HttpRequestMessage request = CreateRequest(method, FileRules.OwnPicturePath, sessionKey);
        request.Content = picture is ReadOnlyMemory<byte> content ? new ReadOnlyMemoryContent(content) : null;
        using HttpResponseMessage response = await channel.Transfers.SendAsync(request, cancellationToken);
        return await ReadErrorAsync(response, cancellationToken);
    }

    /// <summary>Loads everything on a Server as a ZIP file. Only its Admins can do that.</summary>
    /// <param name="channel">The way to the Node.</param>
    /// <param name="sessionKey">From the login, see <see cref="NodeLogin"/>.</param>
    /// <param name="server">Which Server.</param>
    /// <param name="code">From the authenticator app, or a backup code.</param>
    /// <param name="target">Receives the file.</param>
    /// <param name="cancellationToken">Gives up.</param>
    /// <returns>Unspecified if everything has arrived, otherwise why the Node refuses it.</returns>
    /// <exception cref="HttpRequestException">The Node cannot be reached.</exception>
    /// <exception cref="IOException">The connection broke. The export has to start again.</exception>
    public static async Task<ErrorCode> ExportServerAsync(
        NodeChannel channel,
        string sessionKey,
        ServerId server,
        string code,
        Stream target,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateRequest(HttpMethod.Post, $"/api/servers/{server}/export", sessionKey);
        request.Content = JsonContent.Create(
            new ExportServerRequest(code.Trim()),
            FileFormat.Default.ExportServerRequest);
        return await ReceiveAsync(channel, request, target, cancellationToken);
    }

    private static bool IsTemporary(Exception error, CancellationToken cancellationToken)
    {
        // "Conflict" means that the Node has more or less of the file than this side thought.
        return error is HttpRequestException
        {
            StatusCode: null or HttpStatusCode.Conflict or HttpStatusCode.ServiceUnavailable,
        }

            // The Node did not answer in time.
            || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested);
    }

    private static async Task<long> ReadOffsetAsync(
        NodeChannel channel,
        string sessionKey,
        string path,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateRequest(HttpMethod.Head, path, sessionKey);
        using HttpResponseMessage response = await channel.Http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        string? offset = response.Headers.TryGetValues(FileRules.OffsetHeader, out IEnumerable<string>? values)
            ? values.FirstOrDefault()
            : null;
        return long.TryParse(offset, NumberStyles.None, CultureInfo.InvariantCulture, out long arrived)
            ? arrived
            : throw new HttpRequestException("The Node does not say how much has arrived.");
    }

    private static async Task<ErrorCode> SendAsync(
        NodeChannel channel,
        string sessionKey,
        string path,
        Stream content,
        long offset,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = CreateRequest(HttpMethod.Patch, path, sessionKey);
        request.Headers.Add(FileRules.OffsetHeader, offset.ToString(CultureInfo.InvariantCulture));
        request.Content = new FilePart(content, offset);
        using HttpResponseMessage response = await channel.Transfers.SendAsync(request, cancellationToken);
        return await ReadErrorAsync(response, cancellationToken);
    }

    private static async Task<ErrorCode> ReceiveAsync(
        NodeChannel channel,
        HttpRequestMessage request,
        Stream target,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await channel.Transfers.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        ErrorCode error = await ReadErrorAsync(response, cancellationToken);
        if (error == ErrorCode.Unspecified)
        {
            await response.Content.CopyToAsync(target, cancellationToken);
        }

        return error;
    }

    /// <exception cref="HttpRequestException">The Node gives no reason, see <see cref="IsTemporary"/>.</exception>
    private static async Task<ErrorCode> ReadErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return ErrorCode.Unspecified;
        }

        try
        {
            FileRefusal? refusal = await response.Content.ReadFromJsonAsync(
                FileFormat.Default.FileRefusal,
                cancellationToken);
            if (refusal is { ErrorCode: > 0 })
            {
                return (ErrorCode)refusal.ErrorCode;
            }
        }
        catch (JsonException)
        {
            // Handled below, like every other answer without a reason.
        }

        throw new HttpRequestException("The Node has refused the file.", inner: null, response.StatusCode);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string path, string sessionKey)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessionKey);
        return request;
    }
}
