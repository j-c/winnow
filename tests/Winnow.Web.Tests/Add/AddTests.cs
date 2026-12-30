using System.Net;
using System.Text;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;
using static Winnow.Web.Tests.Add.AddTestHelpers;

namespace Winnow.Web.Tests.Add;

/// <summary>Every row of contracts/adding.md, "What happens", on a copy without protection. The others are in <see cref="NotedVideoTests"/>.</summary>
public sealed class AddTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public AddTests()
    {
        _browser = _app.CreateBrowser();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    [Theory]
    [InlineData("same-origin")]
    [InlineData("none")]
    public async Task A_shared_video_is_added_and_the_library_opens(string site)
    {
        using var answer = await _browser.ShareAsync($"A film https://youtu.be/{Video}?si=tracking", site);

        var item = Assert.Single(await _browser.GetLibraryAsync(Ct));
        Assert.Equal("/?added=" + item.Id, answer.LeadsTo());
        Assert.Equal([Video], await _app.VideosAsync());
        Assert.Null(answer.SetCookieFor("winnow.add"));
    }

    [Fact]
    public async Task Without_what_a_link_has_for_tracking()
    {
        using var answer = await _browser.ShareAsync($"https://youtu.be/{Video}?si=tracking&t=42");

        var item = Assert.Single(await _app.ItemsAsync());
        Assert.Equal(Link, item.SubmittedUrl);
    }

    [Fact]
    public async Task An_address_that_the_owner_opened_adds_as_well()
    {
        using var answer = await _browser.OpenAsync($"/add?url=https://youtu.be/{Video}");

        Assert.StartsWith("/?added=", answer.LeadsTo());
        Assert.Equal([Video], await _app.VideosAsync());
    }

    [Fact]
    public async Task A_known_video_opens_its_gist_and_is_not_made_again()
    {
        var id = await _app.SeedGistAsync(Video, "Known", cancellationToken: Ct);

        using var answer = await _browser.ShareAsync($"https://youtu.be/{Video}");

        Assert.Equal("/items/" + id, answer.LeadsTo());
        Assert.Equal("done", Assert.Single(await _browser.GetLibraryAsync(Ct)).Status);
    }

    [Theory]
    [InlineData("POST", "cross-site")]
    [InlineData("POST", "same-site")]
    [InlineData("POST", null)]
    [InlineData("GET", "cross-site")]
    [InlineData("GET", "same-site")]
    [InlineData("GET", "same-origin")]
    [InlineData("GET", null)]
    public async Task What_a_website_sends_is_only_shown_and_the_answer_is_the_same_for_a_known_video(string method, string? site)
    {
        async Task<string> AnswerAsync()
        {
            using var answer = method == "GET"
                ? await _browser.OpenAsync($"/add?url=https://youtu.be/{Video}?si=tracking", site)
                : await _browser.ShareAsync($"https://youtu.be/{Video}?si=tracking", site);
            Assert.False(answer.Headers.Contains("Set-Cookie"));
            return answer.LeadsTo() + (int)answer.StatusCode + answer.Headers + answer.Content.Headers;
        }

        var unknown = await AnswerAsync();
        Assert.Empty(await _app.VideosAsync());
        await _app.SeedGistAsync(Video, "Known", cancellationToken: Ct);

        Assert.StartsWith("/?ask=" + Link + "303", unknown);
        Assert.Equal(unknown, await AnswerAsync());
    }

    [Fact]
    public async Task What_the_browser_asks_for_ahead_of_time_adds_nothing()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/add?url=https://youtu.be/{Video}");
        request.Headers.Add("Sec-Fetch-Site", "none");
        request.Headers.Add("Sec-Purpose", "prefetch;prerender");

        using var answer = await _browser.SendAsync(request, Ct);

        Assert.Equal("/?ask=" + Link, answer.LeadsTo());
        Assert.Empty(await _app.VideosAsync());
    }

    [Theory]
    [InlineData("https://www.youtube.com/@somechannel", "https://www.youtube.com/@somechannel")]
    [InlineData("Two lines\nand  <b>more</b> & more", "Two lines and <b>more</b> & more")]
    [InlineData("//evil.example/", "//evil.example/")]
    [InlineData("", "")]
    public async Task Something_without_a_video_is_only_shown(string text, string shown)
    {
        foreach (var site in new[] { "same-origin", "cross-site" })
        {
            using var answer = await _browser.ShareAsync(text, site);

            Assert.Equal("/?novideo=" + shown, answer.LeadsTo());
        }

        Assert.Empty(await _app.VideosAsync());
    }

    [Fact]
    public async Task Of_a_long_text_only_the_beginning_is_shown()
    {
        using var answer = await _browser.ShareAsync(new string('a', 2000));

        Assert.Equal("/?novideo=" + new string('a', 500), answer.LeadsTo());
    }

    [Fact]
    public async Task What_is_no_form_or_is_empty_brought_nothing()
    {
        HttpContent?[] bodies = [null, new StringContent($"{{\"url\":\"https://youtu.be/{Video}\"}}", Encoding.UTF8, "application/json"), new ByteArrayContent([1, 2, 3])];
        foreach (var body in bodies)
        {
            using var answer = await _browser.SendAsync("same-origin", HttpMethod.Post, "/add", body);

            Assert.Equal("/?novideo=", answer.LeadsTo());
        }

        using var address = await _browser.OpenAsync("/add");
        Assert.Equal("/?novideo=", address.LeadsTo());
        Assert.Empty(await _app.VideosAsync());
    }

    [Fact]
    public async Task A_form_with_a_broken_encoding_is_read_as_far_as_it_goes()
    {
        var body = new ByteArrayContent(Encoding.ASCII.GetBytes($"title=%ZZ%FF%&text=https%3A%2F%2Fyoutu.be%2F{Video}"));
        body.Headers.ContentType = new("application/x-www-form-urlencoded");

        using var answer = await _browser.SendAsync("same-origin", HttpMethod.Post, "/add", body);

        Assert.StartsWith("/?added=", answer.LeadsTo());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task More_than_16_KB_is_refused(bool saysItsLength)
    {
        var form = $"text=https://youtu.be/{Video}+" + new string('a', 17_000);
        HttpContent body = saysItsLength ? new StringContent(form) : new StreamContent(new Unmeasured(Encoding.ASCII.GetBytes(form)));
        body.Headers.ContentType = new("application/x-www-form-urlencoded");

        using var answer = await _browser.SendAsync("same-origin", HttpMethod.Post, "/add", body);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, answer.StatusCode);
        Assert.Empty(await _app.VideosAsync());
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Nothing_else_is_answered(string method)
    {
        using var answer = await _browser.SendAsync("same-origin", new HttpMethod(method), $"/add?url=https://youtu.be/{Video}", null);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, answer.StatusCode);
    }

    /// <summary>FR-028: it is documented with the addresses of the interface, and is no part of the API.</summary>
    [Fact]
    public async Task The_description_of_the_API_does_not_have_it() =>
        Assert.DoesNotContain("\"/add", await _browser.GetStringAsync("/openapi/v1.json", Ct));

    private sealed class Unmeasured(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
