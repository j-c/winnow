using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Winnow.Web.Api.Contracts;

namespace Winnow.TestSupport;

/// <summary>Helpers for using the app as its web interface does: sign in and out with forms, and do everything else through the API.</summary>
public static partial class WebForms
{
    private const string TokenHeader = "RequestVerificationToken";

    /// <summary>A client that keeps cookies and does not follow redirects, so tests can see them.</summary>
    public static HttpClient CreateBrowser(this WinnowAppFactory app) =>
        app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

    /// <summary>What a change needs besides the cookie; null on a copy without protection.</summary>
    public static async Task<string?> GetTokenAsync(this HttpClient client, CancellationToken cancellationToken = default) =>
        (await client.GetFromJsonAsync<Session>("/api/v1/session", cancellationToken))!.CsrfToken;

    /// <summary>The token in the form of a page that the server draws, such as the sign-in.</summary>
    public static async Task<string> GetFormTokenAsync(this HttpClient client, string path, CancellationToken cancellationToken = default)
    {
        var html = await client.GetStringAsync(path, cancellationToken);
        var match = TokenInput().Match(html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : throw new InvalidOperationException("No antiforgery token on " + path);
    }

    public static Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string path, IEnumerable<KeyValuePair<string, string>> fields, string? token, CancellationToken cancellationToken = default) =>
        client.PostAsync(path, new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", token ?? string.Empty)]), cancellationToken);

    /// <summary>One call of the API, with the token when there is one.</summary>
    /// <param name="path">What comes after <c>/api/v1</c>.</param>
    public static async Task<HttpResponseMessage> CallAsync(this HttpClient client, HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path) { Content = body is null ? null : JsonContent.Create(body) };
        if (method != HttpMethod.Get && await client.GetTokenAsync(cancellationToken) is { } token)
        {
            request.Headers.Add(TokenHeader, token);
        }

        return await client.SendAsync(request, cancellationToken);
    }

    public static Task<HttpResponseMessage> SubmitLinkAsync(this HttpClient client, string link, CancellationToken cancellationToken = default) =>
        client.CallAsync(HttpMethod.Post, "/items", new { url = link }, cancellationToken);

    /// <summary>The ID of the item in the answer to a submitted link.</summary>
    public static async Task<string> ItemIdAsync(this Task<HttpResponseMessage> answer)
    {
        var response = await answer;
        return response.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.OK
            ? (await response.Content.ReadFromJsonAsync<SubmitResult>())!.Item.Id
            : throw new InvalidOperationException($"The link was answered with {(int)response.StatusCode}.");
    }

    public static async Task<ItemDetail> GetItemAsync(this HttpClient client, string id, CancellationToken cancellationToken = default) =>
        (await client.GetFromJsonAsync<ItemDetail>($"/api/v1/items/{id}", cancellationToken))!;

    /// <summary>The newest items, without asking for more pages.</summary>
    public static async Task<IReadOnlyList<ItemSummary>> GetLibraryAsync(this HttpClient client, CancellationToken cancellationToken = default) =>
        (await client.GetFromJsonAsync<ItemPage>("/api/v1/items", cancellationToken))!.Items;

    /// <summary>The <c>code</c> of a refusal.</summary>
    public static async Task<string?> ProblemCodeAsync(this HttpResponseMessage response, CancellationToken cancellationToken = default) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("code").GetString();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenInput();
}
