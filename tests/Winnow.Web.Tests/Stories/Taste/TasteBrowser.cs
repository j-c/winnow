using System.Net;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Posts to the app as its pages do: with htmx (the token in a header, a fragment back) or as a plain form.</summary>
internal static class TasteBrowser
{
    public static async Task<HttpResponseMessage> TapAsync(this HttpClient browser, string path, CancellationToken cancellationToken, params (string Name, string Value)[] fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value))),
        };
        request.Headers.Add("RequestVerificationToken", await browser.GetTokenAsync("/", cancellationToken));
        request.Headers.Add("HX-Request", "true");
        return await browser.SendAsync(request, cancellationToken);
    }

    public static async Task<string> HtmlAsync(this HttpResponseMessage response, CancellationToken cancellationToken) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(cancellationToken));

    public static async Task<string> PageAsync(this HttpClient browser, string path, CancellationToken cancellationToken) =>
        WebUtility.HtmlDecode(await browser.GetStringAsync(path, cancellationToken));
}
