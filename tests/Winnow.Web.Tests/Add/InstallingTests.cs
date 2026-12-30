using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;
using static Winnow.Web.Tests.Add.AddTestHelpers;

namespace Winnow.Web.Tests.Add;

/// <summary>What a phone reads before it installs Winnow and puts it into its share menu (008 FR-006, contracts/adding.md, "Installing").</summary>
public sealed class InstallingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> DescriptionAsync(HttpClient browser) =>
        JsonDocument.Parse(await browser.GetStringAsync("/manifest.webmanifest", Ct)).RootElement;

    /// <summary>They hold nothing of the owner. A phone may ask for them without cookies.</summary>
    [Theory]
    [InlineData("/manifest.webmanifest", "application/manifest+json")]
    [InlineData("/sw.js", "text/javascript")]
    [InlineData("/icon-192.png", "image/png")]
    [InlineData("/icon-512.png", "image/png")]
    [InlineData("/icon-maskable-512.png", "image/png")]
    public async Task Its_files_need_no_session(string address, string type)
    {
        using var app = AuthTestHelpers.FormsApp();
        using var browser = app.CreateBrowser();

        using var response = await browser.GetAsync(address, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString()); // a new version of Winnow is seen at once
    }

    [Fact]
    public async Task The_page_leads_to_the_description_also_through_a_login_of_another_program()
    {
        using var app = new WinnowAppFactory();

        var page = await app.CreateBrowser().GetStringAsync("/", Ct);

        Assert.Contains("<link rel=\"manifest\" href=\"/manifest.webmanifest\" crossorigin=\"use-credentials\" />", page);
    }

    [Fact]
    public async Task The_description_has_what_Chrome_asks_for_and_true_sizes()
    {
        using var app = new WinnowAppFactory();
        using var browser = app.CreateBrowser();

        var description = await DescriptionAsync(browser);

        Assert.Equal("Winnow", description.GetProperty("name").GetString());
        Assert.Equal("/", description.GetProperty("id").GetString());
        Assert.Equal("/", description.GetProperty("start_url").GetString());
        Assert.Equal("/", description.GetProperty("scope").GetString());
        Assert.Equal("standalone", description.GetProperty("display").GetString());
        List<string> icons = [];
        foreach (var icon in description.GetProperty("icons").EnumerateArray())
        {
            var picture = await browser.GetByteArrayAsync(icon.GetProperty("src").GetString(), Ct);
            var width = BinaryPrimitives.ReadInt32BigEndian(picture.AsSpan(16));
            var height = BinaryPrimitives.ReadInt32BigEndian(picture.AsSpan(20));
            Assert.Equal($"{width}x{height}", icon.GetProperty("sizes").GetString());
            icons.Add(icon.GetProperty("sizes").GetString() + (icon.TryGetProperty("purpose", out var purpose) ? " " + purpose.GetString() : string.Empty));
        }

        Assert.Equal(["192x192", "512x512", "512x512 maskable"], icons);
    }

    /// <summary>Sent as the description says, with the names that it gives to the fields, a video is added.</summary>
    [Theory]
    [InlineData("title")]
    [InlineData("text")]
    [InlineData("url")]
    public async Task What_the_description_says_about_sharing_is_what_add_reads(string field)
    {
        using var app = new WinnowAppFactory();
        using var browser = app.CreateBrowser();
        var target = (await DescriptionAsync(browser)).GetProperty("share_target");
        Assert.Equal("POST", target.GetProperty("method").GetString());
        Assert.Equal("application/x-www-form-urlencoded", target.GetProperty("enctype").GetString());

        var name = target.GetProperty("params").GetProperty(field).GetString()!;
        using var form = new FormUrlEncodedContent([new(name, $"https://youtu.be/{Video}")]);
        using var answer = await browser.SendAsync("same-origin", HttpMethod.Post, target.GetProperty("action").GetString()!, form);

        Assert.StartsWith("/?added=", answer.LeadsTo());
    }

    /// <summary>FR-011: it is there only so that Chrome does not wait for one (research R4).</summary>
    [Fact]
    public async Task The_background_script_does_nothing()
    {
        using var app = new WinnowAppFactory();

        var script = await app.CreateBrowser().GetStringAsync("/sw.js", Ct);

        Assert.All(script.Split('\n', StringSplitOptions.RemoveEmptyEntries), line => Assert.StartsWith("//", line));
    }
}
