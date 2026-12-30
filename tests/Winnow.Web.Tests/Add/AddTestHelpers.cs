using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Add;

/// <summary>Sends videos to <c>/add</c> as browsers do.</summary>
internal static class AddTestHelpers
{
    public const string Video = "aqz-KE-bpKQ";
    public const string Link = "https://www.youtube.com/watch?v=aqz-KE-bpKQ";
    public const string Other = "eRsGyueVLvQ";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>What a browser does at a secure address, which also decides about cookies that are only for those.</summary>
    public static HttpClient CreateSecureBrowser(this WinnowAppFactory app) => app.CreateClient(
        new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false, BaseAddress = new Uri("https://winnow.example.com") });

    /// <summary>The share menu of a phone, unless another origin is given.</summary>
    public static Task<HttpResponseMessage> ShareAsync(this HttpClient browser, string? text, string? site = "same-origin", string? title = null) =>
        browser.SendAsync(site, HttpMethod.Post, "/add", new FormUrlEncodedContent([new("title", title ?? string.Empty), new("text", text ?? string.Empty)]));

    public static Task<HttpResponseMessage> OpenAsync(this HttpClient browser, string address, string? site = "none") =>
        browser.SendAsync(site, HttpMethod.Get, address, null);

    public static async Task<HttpResponseMessage> SendAsync(this HttpClient browser, string? site, HttpMethod method, string address, HttpContent? content)
    {
        using var request = new HttpRequestMessage(method, address) { Content = content };
        if (site is not null)
        {
            request.Headers.Add("Sec-Fetch-Site", site);
        }

        return await browser.SendAsync(request, Ct);
    }

    /// <summary>Where an answer leads, decoded. It is always a page of this Winnow, and never kept.</summary>
    public static string LeadsTo(this HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var address = response.Headers.Location!.OriginalString;
        Assert.True(address.StartsWith('/') && !address.StartsWith("//", StringComparison.Ordinal), address);
        return Uri.UnescapeDataString(address);
    }

    /// <summary>The address that the browser is sent back to after the sign-in.</summary>
    public static string AfterSignIn(this HttpResponseMessage response) =>
        QueryHelpers.ParseQuery(response.Headers.Location!.OriginalString.Split('?', 2)[1])["returnUrl"].ToString();

    public static async Task<IReadOnlyList<Item>> ItemsAsync(this WinnowAppFactory app) =>
        await app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 100, Ct);

    public static async Task<IReadOnlyList<string>> VideosAsync(this WinnowAppFactory app) => [.. (await app.ItemsAsync()).Select(i => i.VideoId)];
}
