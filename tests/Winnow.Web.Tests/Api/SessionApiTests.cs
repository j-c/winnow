using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Api;

/// <summary>
/// Spec 004: what a page needs to know about its session, and the rules that hold for every address under <c>/api</c>
/// (specs/004-interface-rearchitecture/contracts/api.md).
/// </summary>
public sealed class SessionApiTests
{
    private const string SessionPath = "/api/v1/session";
    private const string TokenHeader = "RequestVerificationToken";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(bool SignedIn, string? Token)> SessionAsync(HttpClient client)
    {
        var session = await client.GetFromJsonAsync<JsonElement>(SessionPath, Ct);
        return (session.GetProperty("signedIn").GetBoolean(), session.GetProperty("csrfToken").GetString());
    }

    private static Task<HttpResponseMessage> SaveDescriptionAsync(HttpClient client, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/taste/description") { Content = JsonContent.Create(new { text = "Only proofs." }) };
        if (token is not null)
        {
            request.Headers.Add(TokenHeader, token);
        }

        return client.SendAsync(request, Ct);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("code").GetString();
    }

    [Fact]
    public async Task Without_protection_there_is_no_session_to_end_and_no_token_is_needed()
    {
        using var app = new WinnowAppFactory();
        using var client = app.CreateClient();

        Assert.Equal((false, null), await SessionAsync(client));
        Assert.Equal(HttpStatusCode.OK, (await SaveDescriptionAsync(client, null)).StatusCode);
    }

    [Theory]
    [InlineData("v1.2.3", "1323454ff57984b72ce7d5b457073cc7a310425a", "v1.2.3", "1323454ff57984b72ce7d5b457073cc7a310425a")]
    [InlineData(null, "1323454ff57984b72ce7d5b457073cc7a310425a", null, "1323454ff57984b72ce7d5b457073cc7a310425a")]
    [InlineData(null, "", null, null)] // an image that was built by hand
    [InlineData(null, null, null, null)]
    public async Task It_says_which_winnow_this_is(string? version, string? commit, string? expectedVersion, string? expectedCommit)
    {
        using var app = new WinnowAppFactory().WithSetting(Build.VersionVariable, version).WithSetting(Build.CommitVariable, commit);
        using var client = app.CreateClient();

        var session = await client.GetFromJsonAsync<JsonElement>(SessionPath, Ct);

        Assert.Equal((expectedVersion, expectedCommit), (session.GetProperty("version").GetString(), session.GetProperty("commit").GetString()));
    }

    [Fact]
    public async Task Whoever_is_not_signed_in_does_not_learn_which_winnow_this_is()
    {
        using var app = AuthTestHelpers.FormsApp().WithSetting(Build.VersionVariable, "v1.2.3");
        using var client = app.CreateClient();

        var response = await client.GetAsync(SessionPath, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.DoesNotContain("v1.2.3", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_session_has_a_token_and_every_change_needs_it()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();
        await browser.LoginAsync();

        var (signedIn, token) = await SessionAsync(browser);

        Assert.True(signedIn);
        Assert.False(string.IsNullOrEmpty(token));
        var refused = await SaveDescriptionAsync(browser, null);
        Assert.Equal((HttpStatusCode.BadRequest, "csrf_failed"), (refused.StatusCode, await CodeAsync(refused)));
        Assert.Equal("csrf_failed", await CodeAsync(await SaveDescriptionAsync(browser, "made up")));
        Assert.Equal(HttpStatusCode.OK, (await SaveDescriptionAsync(browser, token)).StatusCode);
    }

    [Fact]
    public async Task After_signing_in_again_a_change_works_with_the_token_read_anew()
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();
        await browser.LoginAsync();
        var (_, first) = await SessionAsync(browser);
        await browser.PostFormAsync("/logout", [], first, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(SessionPath, Ct)).StatusCode);

        await browser.LoginAsync();
        var (signedIn, second) = await SessionAsync(browser);

        Assert.True(signedIn);
        Assert.Equal(HttpStatusCode.OK, (await SaveDescriptionAsync(browser, second)).StatusCode);
    }

    [Fact]
    public async Task A_session_from_a_provider_has_a_token_too()
    {
        await using var provider = new FakeOidcProvider();
        await provider.StartAsync();
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", provider.Authority)
            .WithSetting("Auth:Oidc:ClientId", FakeOidcProvider.ClientId)
            .WithSetting("Auth:Oidc:ClientSecret", FakeOidcProvider.ClientSecret)
            .WithSetting("Auth:Oidc:AllowedClaim", "sub")
            .WithSetting("Auth:Oidc:AllowedValue", "user-1")
            .WithSetting("Winnow:PublicBaseUrl", "http://winnow.example.com")
            .SyncClockWithBrowser();
        using var browser = app.CreateBrowser();
        using var providerBrowser = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
        var start = await browser.GetAsync("/", Ct);
        var authorize = await providerBrowser.GetAsync(start.Headers.Location, Ct);
        await browser.GetAsync(authorize.Headers.Location!.PathAndQuery, Ct);

        var (signedIn, token) = await SessionAsync(browser);

        Assert.True(signedIn);
        Assert.Equal(HttpStatusCode.OK, (await SaveDescriptionAsync(browser, token)).StatusCode);
    }

    [Theory]
    [InlineData("GET", SessionPath)]
    [InlineData("GET", "/api")]
    [InlineData("GET", "/api/v1/nothing/here")]
    [InlineData("DELETE", "/api/v2/items")]
    public async Task Without_a_session_every_address_is_401_whether_it_exists_or_not(string method, string path)
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();

        var response = await browser.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

        Assert.Equal((HttpStatusCode.Unauthorized, "unauthenticated"), (response.StatusCode, await CodeAsync(response)));
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("GET", "/api")]
    [InlineData("GET", "/api/v1/nothing/here")]
    [InlineData("GET", "/api/v1/items/a/b/c.js")]
    [InlineData("POST", "/api/v1/session")]
    [InlineData("DELETE", "/api/v2/items")]
    public async Task An_address_that_does_not_exist_is_a_problem_and_not_a_page(string method, string path)
    {
        using var app = new WinnowAppFactory();
        using var client = app.CreateBrowser();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (response.StatusCode, await CodeAsync(response)));
    }

    [Theory]
    [InlineData(SessionPath)]
    [InlineData("/api/v1/items")]
    [InlineData("/api/v1/items/unknown")]
    [InlineData("/api/v1/taste/export")]
    [InlineData("/api/v1/events")]
    [InlineData("/api/v1/nothing")]
    public async Task No_answer_is_kept_by_a_browser_or_proxy(string path)
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();
        var refused = await browser.GetAsync(path, Ct);
        await browser.LoginAsync();

        using var answer = await browser.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, Ct);

        Assert.Equal("no-store", refused.Headers.CacheControl?.ToString());
        Assert.Equal("no-store", answer.Headers.CacheControl?.ToString());
    }
}
