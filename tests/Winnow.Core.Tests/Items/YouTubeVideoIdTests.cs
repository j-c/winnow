using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

public class YouTubeVideoIdTests
{
    private const string Id = "dQw4w9WgXcQ";

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com/watch?v=dQw4w9WgXcQ&t=30s")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?si=abc123&t=42")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?feature=share")]
    [InlineData("https://www.youtube.com/v/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLabc&index=3")]
    [InlineData("https://www.youtube.com/watch?feature=share&v=dQw4w9WgXcQ&utm_source=x")]
    [InlineData("  https://youtu.be/dQw4w9WgXcQ  ")]
    [InlineData("www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("youtu.be/dQw4w9WgXcQ")]
    [InlineData("HTTPS://WWW.YOUTUBE.COM/watch?v=dQw4w9WgXcQ")]
    public void Recognises_every_supported_url_form_as_the_same_video(string url)
    {
        Assert.True(YouTubeVideoId.TryParse(url, out var id));
        Assert.Equal(Id, id.Value);
        Assert.Equal(YouTubeVideoId.FromValue(Id), id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://evil.example/https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/playlist?list=PLabc123")]
    [InlineData("https://www.youtube.com/@somechannel")]
    [InlineData("https://www.youtube.com/channel/UCabcdefghijklmnopqrstuv")]
    [InlineData("https://www.youtube.com/watch")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQextra")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgX!Q")]
    [InlineData("https://youtu.be/")]
    [InlineData("ftp://youtu.be/dQw4w9WgXcQ")]
    [InlineData("javascript:alert(1)")]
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
