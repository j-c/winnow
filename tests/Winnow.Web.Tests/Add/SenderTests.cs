using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Winnow.Core.Items;
using Winnow.Web.Add;

namespace Winnow.Web.Tests.Add;

/// <summary>Every row of contracts/adding.md, "Who sent it" (008 FR-023).</summary>
public class SenderTests
{
    private static readonly YouTubeVideoId Video = YouTubeVideoId.FromValue("aqz-KE-bpKQ");

    private static HttpContext Request(string method, StringValues site, string? noted = null, string cookie = "winnow.add")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        if (site.Count > 0)
        {
            context.Request.Headers["Sec-Fetch-Site"] = site;
        }

        if (noted is not null)
        {
            context.Request.Headers.Cookie = $"{cookie}={noted}";
        }

        return context;
    }

    [Theory]
    [InlineData("POST", "same-origin", true)]
    [InlineData("POST", "none", true)]
    [InlineData("POST", "same-site", false)]
    [InlineData("POST", "cross-site", false)]
    [InlineData("POST", "", false)]
    [InlineData("POST", "Same-Origin", false)]
    [InlineData("POST", "something-new", false)]
    [InlineData("POST", null, false)]
    [InlineData("GET", "none", true)]
    [InlineData("GET", "same-origin", false)] // a foreign website, when a sign-in with a form came in between
    [InlineData("GET", "same-site", false)]
    [InlineData("GET", "cross-site", false)]
    [InlineData("GET", null, false)]
    public void What_the_browser_says_decides(string method, string? site, bool own)
    {
        var sender = new Sender("https://winnow.example.com");

        Assert.Equal(own, sender.IsOwn(Request(method, site).Request, Video));
    }

    [Theory]
    [InlineData("GET", "same-origin")]
    [InlineData("GET", "cross-site")]
    [InlineData("GET", null)]
    [InlineData("POST", "cross-site")]
    public void The_noted_video_is_own_whatever_the_browser_says(string method, string? site)
    {
        Assert.True(new Sender("http://winnow.example.com").IsOwn(Request(method, site, "aqz-KE-bpKQ").Request, Video));
        Assert.True(new Sender("https://winnow.example.com").IsOwn(Request(method, site, "aqz-KE-bpKQ", "__Host-winnow.add").Request, Video));
    }

    [Theory]
    [InlineData("eRsGyueVLvQ")]
    [InlineData("AQZ-ke-BPkq")]
    [InlineData("aqz-KE-bpKQ2")]
    [InlineData("")]
    public void Another_noted_video_makes_nothing_own(string noted) =>
        Assert.False(new Sender(null).IsOwn(Request("GET", "cross-site", noted).Request, Video));

    /// <summary>Another program on a neighbouring address can set a cookie of any name but one that begins with __Host-.</summary>
    [Fact]
    public void With_a_secure_address_a_note_that_somebody_else_could_have_set_does_not_count() =>
        Assert.False(new Sender("https://winnow.example.com").IsOwn(Request("GET", "cross-site", "aqz-KE-bpKQ").Request, Video));

    [Fact]
    public void Two_answers_about_the_origin_are_none()
    {
        var context = Request("POST", new StringValues(["same-origin", "cross-site"]));

        Assert.False(new Sender(null).IsOwn(context.Request, Video));
    }

    [Theory]
    [InlineData("prefetch")]
    [InlineData("prefetch;prerender")]
    public void What_the_browser_asks_for_ahead_of_time_is_never_own_and_leaves_the_note_alone(string purpose)
    {
        var context = Request("GET", "none", "aqz-KE-bpKQ");
        context.Request.Headers["Sec-Purpose"] = purpose;
        var sender = new Sender(null);

        Assert.False(sender.IsOwn(context.Request, Video));
        sender.Forget(context);
        Assert.False(context.Response.Headers.ContainsKey("Set-Cookie"));
    }
}
