using System.Net;
using System.Security.Cryptography;
using Winnow.TestSupport;
using Winnow.Web.Auth;

namespace Winnow.Web.Tests.Auth;

public sealed class SessionKeyTests : IDisposable
{
    private readonly string _shared = Path.Combine(Path.GetTempPath(), "winnow-keys-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_shared))
        {
            Directory.Delete(_shared, recursive: true);
        }
    }

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static async Task<HttpStatusCode> HomeWithCookieAsync(WinnowAppFactory app, string cookie)
    {
        using var client = app.CreateBrowser();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Cookie", cookie);
        return (await client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode;
    }

    [Fact]
    public async Task A_cookie_from_one_instance_is_accepted_by_another_with_the_same_key()
    {
        var key = NewKey();
        using var first = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", key);
        using var second = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", key);
        using var client = first.CreateBrowser();
        var cookie = (await client.LoginAsync()).SessionCookieHeader();

        Assert.NotEqual(first.DataDirectory, second.DataDirectory);
        Assert.Equal(HttpStatusCode.OK, await HomeWithCookieAsync(second, cookie));
    }

    [Fact]
    public async Task A_cookie_is_refused_by_an_instance_with_a_different_key()
    {
        using var first = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", NewKey());
        using var second = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", NewKey());
        using var client = first.CreateBrowser();
        var cookie = (await client.LoginAsync()).SessionCookieHeader();

        Assert.Equal(HttpStatusCode.Redirect, await HomeWithCookieAsync(second, cookie));
    }

    [Fact]
    public async Task Without_a_key_secret_a_key_ring_is_created_on_the_data_volume_and_reused_after_restart()
    {
        string cookie;
        using (var first = AuthTestHelpers.FormsApp().WithSetting("Winnow:DataDirectory", _shared))
        {
            using var client = first.CreateBrowser();
            cookie = (await client.LoginAsync()).SessionCookieHeader();
        }

        Assert.NotEmpty(Directory.GetFiles(Path.Combine(_shared, "keys"), "*.xml"));
        using var restarted = AuthTestHelpers.FormsApp().WithSetting("Winnow:DataDirectory", _shared);
        Assert.Equal(HttpStatusCode.OK, await HomeWithCookieAsync(restarted, cookie));
    }

    [Fact]
    public void The_startup_log_names_the_source_and_never_the_key()
    {
        var key = NewKey();
        using var withKey = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", key);
        withKey.CreateClient();
        using var without = AuthTestHelpers.FormsApp();
        without.CreateClient();

        Assert.Contains("from the DataProtection:Key secret", withKey.Logs.All);
        Assert.DoesNotContain(key, withKey.Logs.All);
        Assert.Contains(Path.Combine(without.DataDirectory, "keys"), without.Logs.All);
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("c2hvcnQ=")]
    public void A_malformed_key_refuses_to_start_and_names_the_setting(string key)
    {
        using var app = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", key);

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("DataProtection:Key", AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void The_secret_key_ring_is_read_only()
    {
        var repository = new SecretKeyXmlRepository(RandomNumberGenerator.GetBytes(32));

        Assert.Single(repository.GetAllElements());
        Assert.Throws<NotSupportedException>(() => repository.StoreElement(new System.Xml.Linq.XElement("x"), "x"));
    }
}
