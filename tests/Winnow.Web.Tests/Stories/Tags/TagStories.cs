using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Tags;

/// <summary>What the story tests of spec 005 do again and again: script an invented video, submit it and wait until it is finished.</summary>
internal static class TagStories
{
    public static CaptionResult Captions(string title, string channel = "The Example Channel") => CaptionResult.Success(new CaptionContent(
        new VideoDetails(title, channel, null, 600, null, new DateOnly(2026, 3, 4)), "en", TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))]));

    public static GistOutput Gist(string tldr) => new(tldr, [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "People who bake at home.", []);

    public static async Task<string> SubmitAsync(this WinnowAppFactory app, HttpClient browser, string video, string title, string tldr, CancellationToken ct)
    {
        app.Captions.For(video, Captions(title));
        app.Llm.Returns(Gist(tldr));
        return await browser.SubmitLinkAsync("https://youtu.be/" + video, ct).ItemIdAsync();
    }

    public static async Task<string> SubmitDoneAsync(this WinnowAppFactory app, HttpClient browser, string video, string title, string tldr, CancellationToken ct)
    {
        var id = await app.SubmitAsync(browser, video, title, tldr, ct);
        await app.WaitForItemAsync(id, i => i.Status is ItemStatus.Done or ItemStatus.Failed, ct);
        return id;
    }
}
