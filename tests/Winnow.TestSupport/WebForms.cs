using System.Net;
using System.Text.RegularExpressions;

namespace Winnow.TestSupport;

/// <summary>Helpers for driving the server-rendered UI like a browser: fetch the antiforgery token, post forms.</summary>
public static partial class WebForms
{
    /// <summary>A client that keeps cookies and does not follow redirects, so tests can see them.</summary>
    public static HttpClient CreateBrowser(this WinnowAppFactory app) =>
        app.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });

    public static async Task<string> GetTokenAsync(this HttpClient client, string path = "/", CancellationToken cancellationToken = default)
    {
        var html = await client.GetStringAsync(path, cancellationToken);
        var match = TokenInput().Match(html);
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : throw new InvalidOperationException("No antiforgery token on " + path);
    }

    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string path, IEnumerable<KeyValuePair<string, string>> fields, string? token = null, CancellationToken cancellationToken = default)
    {
        var all = fields.ToList();
        all.Add(new("__RequestVerificationToken", token ?? await client.GetTokenAsync("/", cancellationToken)));
        return await client.PostAsync(path, new FormUrlEncodedContent(all), cancellationToken);
    }

    public static Task<HttpResponseMessage> SubmitLinkAsync(this HttpClient client, string link, CancellationToken cancellationToken = default) =>
        client.PostFormAsync("/items", [new("Link", link)], cancellationToken: cancellationToken);

    /// <summary>The item ID in a redirect to <c>/Items/{id}</c>.</summary>
    public static string ItemIdFromRedirect(this HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.Redirect)
        {
            throw new InvalidOperationException($"Expected a redirect but got {(int)response.StatusCode}.");
        }

        var location = response.Headers.Location!.OriginalString;
        var match = ItemPath().Match(location);
        return match.Success ? match.Groups[1].Value : throw new InvalidOperationException("Unexpected redirect target " + location);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex TokenInput();

    [GeneratedRegex(@"/[Ii]tems/([0-9A-Za-z]+)$")]
    private static partial Regex ItemPath();
}
