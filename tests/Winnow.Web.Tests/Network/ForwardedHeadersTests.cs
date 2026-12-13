using Winnow.TestSupport;
using Winnow.Web.Network;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Network;

public sealed class ForwardedHeadersTests
{
    private static async Task<string> LoginRedirectAsync(WinnowAppFactory app)
    {
        using var client = app.CreateBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-Host", "winnow.example.net");
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.Headers.Location!.OriginalString;
    }

    [Fact]
    public async Task Forwarded_headers_are_ignored_when_no_proxy_is_trusted()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("203.0.113.7");

        Assert.StartsWith("http://localhost/login", await LoginRedirectAsync(app));
    }

    [Fact]
    public async Task Forwarded_headers_are_ignored_from_an_address_that_is_not_trusted()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("198.51.100.5").WithSetting("Network:TrustedNetworks:0", "203.0.113.0/24");

        Assert.StartsWith("http://localhost/login", await LoginRedirectAsync(app));
    }

    [Fact]
    public async Task Forwarded_headers_are_honoured_from_a_trusted_network()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("203.0.113.7").WithSetting("Network:TrustedNetworks:0", "203.0.113.0/24");

        Assert.StartsWith("https://winnow.example.net/login", await LoginRedirectAsync(app));
    }

    [Fact]
    public async Task Forwarded_headers_are_honoured_from_a_trusted_proxy()
    {
        using var app = AuthTestHelpers.FormsApp().WithRemoteIp("198.51.100.5").WithSetting("Network:TrustedProxies:0", "198.51.100.5");

        Assert.StartsWith("https://winnow.example.net/login", await LoginRedirectAsync(app));
    }

    [Fact]
    public async Task US5_S9_Plain_http_works_fully_with_login()
    {
        using var app = AuthTestHelpers.FormsApp("http://winnow.example.com");
        using var client = app.CreateBrowser();

        var start = await client.GetAsync("/", TestContext.Current.CancellationToken);
        var login = await client.LoginAsync();
        var home = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.StartsWith("http://winnow.example.com/login", start.Headers.Location!.OriginalString);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, home.StatusCode);
    }

    [Theory]
    [InlineData("Network:TrustedProxies:0", "not-an-ip")]
    [InlineData("Network:TrustedNetworks:0", "203.0.113.0/99")]
    public void A_bad_trust_setting_refuses_to_start_and_names_the_key(string key, string value)
    {
        using var app = AuthTestHelpers.FormsApp().WithSetting(key, value);

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains(key[..key.LastIndexOf(':')], AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void Trust_is_off_by_default()
    {
        Assert.False(new NetworkOptions().HasTrust);
    }
}
