using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Tavrn.Client;

/// <summary>
/// Logs this device in to a Node and out again. Both go through the REST API, before the live connection.
/// </summary>
public static class NodeLogin
{
    /// <summary>Logs in with everything at once.</summary>
    /// <param name="channel">The way to the Node.</param>
    /// <param name="username">Upper and lower case count as the same.</param>
    /// <param name="password">The password of the account.</param>
    /// <param name="code">From the authenticator app, or a backup code.</param>
    /// <param name="deviceName">Shown to the owner of the account in the list of devices.</param>
    /// <param name="cancellationToken">Gives up waiting.</param>
    /// <exception cref="HttpRequestException">
    /// The Node cannot be reached, or <see cref="NodeChannel.HasWrongKey"/> is true.
    /// </exception>
    public static async Task<LoginAnswer> LogInAsync(
        NodeChannel channel,
        string username,
        string password,
        string code,
        string deviceName,
        CancellationToken cancellationToken)
    {
        // The same letter can be stored in several ways. The Node expects this one, so a password works on every
        // device.
        string tidyPassword = password.Normalize(NormalizationForm.FormC);
        var request = new LoginRequest(username.Trim(), tidyPassword, code.Trim(), deviceName, IsBrowser: false);

        using HttpResponseMessage response = await channel.Http.PostAsJsonAsync(
            "/api/login",
            request,
            LoginFormat.Default.LoginRequest,
            cancellationToken);
        return await ReadAsync(response, cancellationToken);
    }

    /// <summary>Logs this device out. The session key is worthless afterwards.</summary>
    /// <returns>True if the device is logged out, also if it already was before.</returns>
    /// <exception cref="HttpRequestException">
    /// The Node cannot be reached, or <see cref="NodeChannel.HasWrongKey"/> is true.
    /// </exception>
    public static async Task<bool> LogOutAsync(
        NodeChannel channel,
        string sessionKey,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/logout");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessionKey);
        using HttpResponseMessage response = await channel.Http.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.Unauthorized;
    }

    private static async Task<LoginAnswer> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            LoginAnswer? answer = await response.Content.ReadFromJsonAsync(
                LoginFormat.Default.LoginAnswer,
                cancellationToken);
            if (answer is not null && (answer.SessionKey is not null || answer.Error is not null))
            {
                return answer;
            }
        }
        catch (JsonException)
        {
            // Handled below, like every other answer that makes no sense.
        }

        throw new HttpRequestException("The answer to the login makes no sense.", inner: null, response.StatusCode);
    }
}
