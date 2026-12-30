using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

/// <summary>What a phone hands over when something is shared (008 FR-008, data-model.md "Shared text").</summary>
public class SharedTextTests
{
    private const string Id = "aqz-KE-bpKQ";
    private const string Other = "eRsGyueVLvQ";

    private static string? VideoIn(string? title = null, string? text = null, string? url = null) => new SharedText(title, text, url).FindVideo()?.Value;

    [Theory]
    [InlineData("https://youtu.be/aqz-KE-bpKQ")]
    [InlineData("https://youtu.be/aqz-KE-bpKQ?si=tracking&t=42")]
    [InlineData("https://youtube.com/watch?v=aqz-KE-bpKQ&si=tracking")] // what the YouTube app on Android sent on 2026-12-30
    [InlineData("youtu.be/aqz-KE-bpKQ")]
    [InlineData("A film about a rabbit https://youtu.be/aqz-KE-bpKQ")]
    [InlineData("https://youtu.be/aqz-KE-bpKQ is worth a look")]
    [InlineData("A film about a rabbit\n\nhttps://youtu.be/aqz-KE-bpKQ\r\nShared by a friend")]
    [InlineData("Watch this:\thttps://www.youtube.com/watch?v=aqz-KE-bpKQ&list=PLabc.")]
    [InlineData("Have you seen https://youtu.be/aqz-KE-bpKQ?")]
    [InlineData("(https://youtu.be/aqz-KE-bpKQ)")]
    [InlineData("a film (see https://m.youtube.com/watch?v=aqz-KE-bpKQ).")]
    [InlineData("<https://youtu.be/aqz-KE-bpKQ>, which is free")]
    [InlineData("“https://youtu.be/aqz-KE-bpKQ”")]
    [InlineData("'https://youtu.be/aqz-KE-bpKQ'!")]
    [InlineData("https://example.com/page and https://youtu.be/aqz-KE-bpKQ")]
    [InlineData("https://youtu.be/aqz-KE-bpKQ https://youtu.be/eRsGyueVLvQ")]
    public void The_link_is_found_with_anything_around_it(string text)
    {
        Assert.Equal(Id, VideoIn(text: text));
        Assert.Equal(Id, VideoIn(title: text));
        Assert.Equal(Id, VideoIn(url: text));
    }

    [Theory]
    [InlineData("https://youtu.be/-_aqzKEbpK-", "-_aqzKEbpK-")]
    [InlineData("(https://youtu.be/__________-)", "__________-")]
    public void What_belongs_to_a_video_is_not_taken_for_punctuation(string text, string video) => Assert.Equal(video, VideoIn(text: text));

    [Fact]
    public void The_field_for_links_counts_before_the_text_and_the_text_before_the_title()
    {
        Assert.Equal(Id, VideoIn(title: $"https://youtu.be/{Other}", text: $"https://youtu.be/{Other}", url: $"https://youtu.be/{Id}"));
        Assert.Equal(Id, VideoIn(title: $"https://youtu.be/{Other}", text: $"https://youtu.be/{Id}"));
        Assert.Equal(Id, VideoIn(title: "A film", text: $"https://youtu.be/{Id}", url: "https://example.com/"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n ")]
    [InlineData("just words, and a full stop.")]
    [InlineData("https://www.youtube.com/@somechannel")]
    [InlineData("https://www.youtube.com/playlist?list=PLabc123")]
    [InlineData("https://example.com/watch?v=aqz-KE-bpKQ")]
    [InlineData("https://evil.example/?https://youtu.be/aqz-KE-bpKQ")]
    [InlineData("()., \"\" ...")]
    public void Anything_else_has_no_video(string? text) => Assert.Null(VideoIn(text, text, text));

    [Fact]
    public void A_text_without_a_video_is_shown_from_the_first_field_that_is_not_empty_as_one_line()
    {
        Assert.Equal("https://example.com/", new SharedText("A page", "https://example.com/", " ").Shown);
        Assert.Equal("A page", new SharedText(" A page ", "", null).Shown);
        Assert.Equal("one two three", new SharedText(null, "one\r\n two\t\tthree\n", null).Shown);
        Assert.Equal(string.Empty, new SharedText(null, null, null).Shown);
    }

    [Fact]
    public void A_long_text_is_cut_but_not_within_a_character()
    {
        Assert.Equal(new string('a', 500), new SharedText(null, new string('a', 2000), null).Shown);
        Assert.Equal(new string('a', 499), new SharedText(null, new string('a', 499) + "😀 and more", null).Shown);
    }
}
