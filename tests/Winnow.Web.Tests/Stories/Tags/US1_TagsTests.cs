using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Tags;

/// <summary>Spec 005 US1: new gists have tags. How they look is tested in Winnow.E2E.Tests/Tags.</summary>
public sealed class US1_TagsTests : IDisposable
{
    private const string Video = "aaaaaaaaaaa";
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US1_TagsTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<IReadOnlyList<string>> TagsAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!.Tags;

    [Fact]
    public async Task US1_S1_A_submitted_video_has_tags_when_its_gist_is_finished()
    {
        _app.Llm.ReturnsTags("Rye Bread", "sourdough", "baking");

        var id = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);

        Assert.Equal(["rye bread", "sourdough", "baking"], await TagsAsync(id));
    }

    [Fact]
    public async Task What_the_gist_is_about_is_a_tag_also_when_the_channel_has_that_name()
    {
        _app.Captions.For(Video, TagStories.Captions("Rye at home", channel: "Rye Bread"));
        _app.Llm.Returns(TagStories.Gist("How rye bread behaves."));
        _app.Llm.ReturnsTags("rye bread", "sourdough", "baking");

        var id = await _browser.SubmitLinkAsync("https://youtu.be/" + Video, Ct).ItemIdAsync();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);

        Assert.Equal(["rye bread", "sourdough", "baking"], await TagsAsync(id));
    }

    [Fact]
    public async Task US1_S6_Suggesting_again_and_rating_change_neither_the_tags_nor_best_for()
    {
        _app.Llm.ReturnsTags("rye bread", "baking");
        var id = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);
        _app.Llm.ReturnsVerdict("skip", "Another reason.").ReturnsTags("something else");

        await _browser.RateAsync(id, "watch", Ct, ["needed_the_detail"], "Rye bread is what I bake.");
        await _browser.SuggestAgainAsync(id, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        var gist = (await _browser.GetItemAsync(id, Ct)).Gist!;
        Assert.Equal(("Another reason.", "watch"), (gist.Suggestion!.Reason, gist.Rating!.Verdict));
        Assert.Equal(["rye bread", "baking"], gist.Tags);
        Assert.Equal("People who bake at home.", gist.Audience);
        Assert.Single(_app.Llm.Requests, r => r.Task == "tags");
    }

    [Fact]
    public async Task The_steps_for_gist_and_verdict_are_told_the_same_with_and_without_tags_in_the_library()
    {
        await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);
        using var other = new WinnowAppFactory();
        using var browser = other.CreateBrowser();
        await other.SeedGistAsync("bbbbbbbbbbb", tags: ["rye bread", "baking"], cancellationToken: Ct);
        other.Llm.ReturnsTags("rye bread");
        await other.SubmitDoneAsync(browser, Video, "Rye at home", "How rye dough behaves.", Ct);

        Assert.Equal(["gist", "verdict", "tags"], _app.Llm.Requests.Select(r => r.Task));
        foreach (var task in new[] { "gist", "verdict" })
        {
            Assert.Equal(Told(_app, task), Told(other, task));
        }

        static (string, string, string, int?) Told(WinnowAppFactory app, string task)
        {
            var request = app.Llm.Requests.Single(r => r.Task == task);
            return (request.SystemPrompt, request.UserContent, request.OutputSchemaJson, request.MaxOutputTokens);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Deleting_a_gist_deletes_its_tags_and_its_video_gets_new_ones_when_it_comes_back(bool rated, bool forget)
    {
        _app.Llm.ReturnsTags("rye bread", "baking");
        var id = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);
        if (rated)
        {
            await _browser.RateAsync(id, "skip", Ct);
        }

        await _browser.DeleteGistAsync(id, Ct, forget);
        Assert.Empty((await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct))?.Tags ?? []);

        _app.Llm.ReturnsTags("grains");
        var again = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);

        Assert.Equal(["grains"], await TagsAsync(again));
        Assert.Equal(rated && !forget ? "skip" : null, (await _browser.GetItemAsync(again, Ct)).Gist!.Rating?.Verdict);
    }

    [Fact]
    public async Task Without_tags_the_gist_is_finished_and_has_none()
    {
        _app.Llm.FailsTags(LlmErrorKind.InvalidOutput);

        var id = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);

        var item = await _browser.GetItemAsync(id, Ct);
        Assert.Equal(("done", "watch", null), (item.Status, item.Verdict, item.Failure));
        Assert.Empty(item.Gist!.Tags);
    }
}
