using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Tags;

/// <summary>Spec 005 US2: the same subject gets the same tag. How well a real model does this is for the evaluation.</summary>
public sealed class US2_SameTagTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US2_SameTagTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SubmitAsync(string video, string title) => _app.SubmitDoneAsync(_browser, video, title, "A summary of " + title, Ct);

    private async Task<string> TagsAsync(string id) => string.Join(", ", (await _browser.GetItemAsync(id, Ct)).Gist!.Tags);

    /// <summary>The line of the request to the tag step that names the tags of the library.</summary>
    private static string Library(Core.Llm.LlmRequest request) => request.UserContent.Split('\n')[1];

    [Fact]
    public async Task US2_S1_Another_video_on_the_subject_gets_the_tag_that_is_there()
    {
        _app.Llm.ReturnsTags("sourdough", "baking");
        await SubmitAsync("aaaaaaaaaaa", "Bread that rises by itself");
        _app.Llm.ComputesTags((r, _) => Library(r).Split(", ").Contains("sourdough") ? ["sourdough"] : ["natural leavening"]);

        var second = await SubmitAsync("bbbbbbbbbbb", "Feeding a starter");

        Assert.Equal("sourdough", await TagsAsync(second));
    }

    [Fact]
    public async Task US2_S2_A_new_subject_gets_new_tags_and_none_only_because_it_is_there()
    {
        await _app.SeedGistAsync("aaaaaaaaaaa", tags: ["sourdough", "baking"], cancellationToken: Ct);
        _app.Llm.ReturnsTags("bicycle repair", "cycling");

        var id = await SubmitAsync("bbbbbbbbbbb", "A squeaking chain");

        Assert.Equal("bicycle repair, cycling", await TagsAsync(id));
        Assert.Contains("Never use one only because it is there", _app.Llm.Requests.Single(r => r.Task == "tags").SystemPrompt);

        // And the next one finds these as well.
        await SubmitAsync("ccccccccccc", "Something else");
        Assert.Equal("baking, bicycle repair, cycling, sourdough", Library(_app.Llm.Requests.Last(r => r.Task == "tags")));
    }

    [Fact]
    public async Task US2_S3_Another_spelling_becomes_the_one_of_the_library()
    {
        await _app.SeedGistAsync("aaaaaaaaaaa", tags: ["high altitude"], cancellationToken: Ct);
        _app.Llm.ReturnsTags("High-Altitude");

        Assert.Equal("high altitude", await TagsAsync(await SubmitAsync("bbbbbbbbbbb", "Thin air")));
    }

    [Fact]
    public async Task Two_videos_at_the_same_time_do_not_wait_for_each_other()
    {
        using var gate = new ManualResetEventSlim(false);
        using var app = new WinnowAppFactory().WithSetting("Winnow:Workers", "2");
        using var browser = app.CreateBrowser();
        app.Llm.ReturnsTagsAfter(gate, "sourdough").ReturnsTags("natural leavening");
        app.Llm.Returns(TagStories.Gist("One.")).Returns(TagStories.Gist("Two."));
        app.Captions.For("aaaaaaaaaaa", TagStories.Captions("One"));
        app.Captions.For("bbbbbbbbbbb", TagStories.Captions("Two"));

        var first = await browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        await WaitUntilAskedAsync(app);
        var second = await browser.SubmitLinkAsync("https://youtu.be/bbbbbbbbbbb", Ct).ItemIdAsync();

        await app.WaitForItemAsync(second, i => i.Status == ItemStatus.Done, Ct);
        Assert.NotEqual("done", (await browser.GetItemAsync(first, Ct)).Status);
        gate.Set();
        await app.WaitForItemAsync(first, i => i.Status == ItemStatus.Done, Ct);
        Assert.Equal(["sourdough"], (await browser.GetItemAsync(first, Ct)).Gist!.Tags);
        Assert.Equal(["natural leavening"], (await browser.GetItemAsync(second, Ct)).Gist!.Tags);
    }

    private static async Task WaitUntilAskedAsync(WinnowAppFactory app)
    {
        while (app.Llm.Requests.All(r => r.Task != "tags"))
        {
            await Task.Delay(10, Ct);
        }
    }
}
