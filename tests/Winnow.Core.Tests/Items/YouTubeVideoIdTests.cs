using System.Text.Json;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

public class YouTubeVideoIdTests
{
    private const string Id = "dQw4w9WgXcQ";

    /// <summary>The browser button has the same rule in JavaScript, and is tested with the same links (008 FR-001).</summary>
    private static readonly JsonElement Links =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Fixtures, "youtube-links.json"))).RootElement;

    public static TheoryData<string, string> Videos =>
        new(Links.GetProperty("videos").EnumerateArray().Select(l => (l.GetProperty("link").GetString()!, l.GetProperty("id").GetString()!)));

    public static TheoryData<string?> Others => new((string?[])[null, .. Links.GetProperty("others").EnumerateArray().Select(l => l.GetString())]);

    [Theory]
    [MemberData(nameof(Videos))]
    public void Recognises_every_supported_url_form_as_the_same_video(string url, string video)
    {
        Assert.True(YouTubeVideoId.TryParse(url, out var id));
        Assert.Equal(video, id.Value);
        Assert.Equal(YouTubeVideoId.FromValue(video), id);
    }

    [Theory]
    [MemberData(nameof(Others))]
    public void Rejects_everything_else(string? url)
    {
        Assert.False(YouTubeVideoId.TryParse(url, out var id));
        Assert.Equal(default, id);
    }

    [Fact]
    public void Rejects_overlong_input()
    {
        var url = "https://www.youtube.com/watch?v=" + Id + "&x=" + new string('a', 3000);

        Assert.False(YouTubeVideoId.TryParse(url, out _));
    }

    [Fact]
    public void Builds_watch_urls_with_an_optional_start_time()
    {
        var id = YouTubeVideoId.FromValue(Id);

        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", id.WatchUrl());
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=90s", id.WatchUrl(90));
        Assert.Equal(Id, id.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("tooshort")]
    [InlineData("dQw4w9WgXcQ1")]
    [InlineData("dQw4w9WgX/Q")]
    public void FromValue_rejects_malformed_ids(string value)
    {
        Assert.Throws<ArgumentException>(() => YouTubeVideoId.FromValue(value));
    }
}
