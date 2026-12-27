using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Tags;

/// <summary>Spec 005 US3: a whole gist is made again. How a page shows it is tested in Winnow.E2E.Tests/Tags/US3_ReprocessTests.cs.</summary>
public sealed class US3_ReprocessTests : IDisposable
{
    private const string Video = "aaaaaaaaaaa";
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US3_ReprocessTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SeedAsync(string video = Video, string[]? tags = null) => _app.SeedGistAsync(
        video, "Rye at home", additions: [new(100, "A look at the oven", AdditionKind.Substance)], verdict: "skim", reason: "The old reason.", marks: ["A1"],
        tags: tags, audience: "Old readers.", cancellationToken: Ct);

    private async Task<Winnow.Web.Api.Contracts.Gist> GistAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!;

    private Task<Item> UntilDoneAsync(string id) => _app.WaitForItemAsync(id, i => i.ReprocessState == ReprocessState.None && i.SuggestionState == SuggestionState.Ready, Ct);

    /// <summary>All that the API says about an item, without the state of the reprocessing.</summary>
    private static async Task<string> ShownAsync(HttpClient browser, string id)
    {
        var item = JsonNode.Parse(await browser.GetStringAsync($"/api/v1/items/{id}", Ct))!;
        item["gist"]!.AsObject().Remove("reprocessState");
        item["gist"]!.AsObject().Remove("reprocessFailure");
        return item.ToJsonString();
    }

    private static async Task<string> StoredAsync(WinnowAppFactory app, string id) => JsonSerializer.Serialize(await app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct));

    [Fact]
    public async Task US3_S2_and_S3_The_old_gist_stays_until_the_new_one_with_tags_best_for_and_suggestion_is_there()
    {
        var id = await SeedAsync();
        var before = await ShownAsync(_browser, id);
        using var gate = new ManualResetEventSlim(false);
        _app.Llm.Returns(TagStories.Gist("How rye dough behaves.")).ReturnsVerdict("watch", "The new reason.").ReturnsTagsAfter(gate, "rye bread", "baking");

        Assert.Equal(HttpStatusCode.Accepted, (await _browser.ReprocessAsync(id, Ct)).StatusCode);
        while (_app.Llm.Requests.Count < 3)
        {
            await Task.Delay(10, Ct);
        }

        // Gist and verdict are made by now, and nothing of them shows.
        Assert.Equal("pending", (await GistAsync(id)).ReprocessState);
        Assert.Equal(before, await ShownAsync(_browser, id));

        gate.Set();
        await UntilDoneAsync(id);
        var gist = await GistAsync(id);
        Assert.Equal(("How rye dough behaves.", "People who bake at home.", "The new reason."), (gist.Tldr, gist.Audience, gist.Suggestion!.Reason));
        Assert.Equal(["rye bread", "baking"], gist.Tags);
        Assert.Equal(["one", "two", "three"], gist.KeyPoints.Select(k => k.Text));
    }

    [Fact]
    public async Task US3_S4_Rating_watched_mark_and_place_in_the_list_stay()
    {
        await SeedAsync("bbbbbbbbbbb");
        var id = await SeedAsync();
        await SeedAsync("ccccccccccc");
        await _browser.RateAsync(id, "watch", Ct, ["needed_the_detail"]);
        await _browser.SetWatchedAsync(id, true, Ct);
        var (rating, rows) = ((await GistAsync(id)).Rating, (await _browser.GetLibraryAsync(Ct)).Select(i => i.Id).ToArray());
        var before = await _browser.GetItemAsync(id, Ct);
        _app.Time.Advance(TimeSpan.FromDays(3));
        _app.Llm.Returns(TagStories.Gist("How rye dough behaves."));

        await _browser.ReprocessAsync(id, Ct);
        await UntilDoneAsync(id);

        // A rating quotes the gist it belongs to, and that is the new one now. All that the owner said, and what they answered, is the same.
        Assert.Equivalent(rating! with { Tldr = "How rye dough behaves." }, (await GistAsync(id)).Rating, strict: true);
        var library = await _browser.GetLibraryAsync(Ct);
        Assert.Equal(rows, library.Select(i => i.Id));
        Assert.Equal((true, "watch"), (library[1].Watched, library[1].OwnersVerdict));

        // Only the gist itself has a new date.
        Assert.Equal((before.CreatedAt, before.CompletedAt), (library[1].CreatedAt, library[1].CompletedAt));
        Assert.Equal(before.Gist!.CreatedAt.AddDays(3), (await GistAsync(id)).CreatedAt, TimeSpan.FromMinutes(1));
    }

    [Theory]
    [InlineData("gist")]
    [InlineData("verdict")]
    public async Task US3_S5_Whatever_step_fails_every_value_of_the_old_gist_is_the_same_and_it_can_be_tried_again(string step)
    {
        var id = await SeedAsync(tags: ["old tag"]);
        var (shown, stored) = (await ShownAsync(_browser, id), await StoredAsync(_app, id));
        for (var tries = 0; tries < Item.MaxAutomaticAttempts; tries++)
        {
            _ = step == "gist"
                ? _app.Llm.Fails(LlmErrorKind.InvalidOutput)
                : _app.Llm.Returns(TagStories.Gist("Never seen.")).FailsVerdict(LlmErrorKind.InvalidOutput);
        }

        await _browser.ReprocessAsync(id, Ct);
        await _app.WaitForFailedReprocessingAsync(id, Ct);

        Assert.Equal((shown, stored), (await ShownAsync(_browser, id), await StoredAsync(_app, id)));
        Assert.Equal(("failed", "provider_invalid_response"), ((await GistAsync(id)).ReprocessState, (await GistAsync(id)).ReprocessFailure!.Code));

        _app.Llm.Returns(TagStories.Gist("How rye dough behaves.")).FailsTags(LlmErrorKind.InvalidOutput);
        await _browser.ReprocessAsync(id, Ct);
        await UntilDoneAsync(id);
        var gist = await GistAsync(id);
        Assert.Equal(("How rye dough behaves.", null), (gist.Tldr, gist.ReprocessFailure));
        Assert.Equal(["old tag"], gist.Tags); // no new ones could be made
    }

    [Fact]
    public async Task US3_S6_It_works_without_youtube_because_the_captions_are_kept()
    {
        _app.Llm.ReturnsTags("old tag");
        var id = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "How rye dough behaves.", Ct);
        _app.Captions.For(Video, CaptionResult.Failed(FailureCode.VideoUnavailable, "gone"));
        _app.Llm.Returns(TagStories.Gist("Made from what was kept.")).ReturnsTags("rye bread");

        await _browser.ReprocessAsync(id, Ct);
        await UntilDoneAsync(id);

        Assert.Equal(("Made from what was kept.", "rye bread"), ((await GistAsync(id)).Tldr, Assert.Single((await GistAsync(id)).Tags)));
        var asked = _app.Llm.Requests.Where(r => r.Task == "gist").ToArray();
        Assert.Equal(asked[0].UserContent, asked[1].UserContent);
    }

    [Theory]
    [InlineData("gist")]
    [InlineData("verdict")]
    [InlineData("tags")]
    public async Task Stopped_by_a_restart_at_any_step_the_old_gist_is_whole_and_the_new_one_is_made_by_itself(string step)
    {
        var shared = Path.Combine(Path.GetTempPath(), "winnow-restart-" + Guid.NewGuid().ToString("N"));
        try
        {
            string id, shown, stored;
            await using (var first = new WinnowAppFactory().WithSetting("Winnow:DataDirectory", shared))
            using (var browser = first.CreateBrowser())
            {
                id = await first.SeedGistAsync(Video, "Rye at home", additions: [], tags: ["old tag"], cancellationToken: Ct);
                (shown, stored) = (await ShownAsync(browser, id), await StoredAsync(first, id));
                var reached = new TaskCompletionSource();
                first.Llm.Returns(TagStories.Gist("Never seen."));
                first.Llm.Before = (request, stopped) =>
                {
                    if (request.Task != step)
                    {
                        return Task.CompletedTask;
                    }

                    reached.TrySetResult();
                    return Task.Delay(Timeout.Infinite, stopped);
                };

                await browser.ReprocessAsync(id, Ct);
                await reached.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct);
            }

            await using var second = new WinnowAppFactory().WithSetting("Winnow:DataDirectory", shared);
            using var gate = new ManualResetEventSlim(false);
            second.Llm.Returns(TagStories.Gist("How rye dough behaves.")).ReturnsTagsAfter(gate, "rye bread");
            using var again = second.CreateBrowser();
            Assert.Equal((shown, stored), (await ShownAsync(again, id), await StoredAsync(second, id)));

            gate.Set();
            await second.WaitForItemAsync(id, i => i.ReprocessState == ReprocessState.None, Ct);
            var gist = (await again.GetItemAsync(id, Ct)).Gist!;
            Assert.Equal(("How rye dough behaves.", "rye bread"), (gist.Tldr, Assert.Single(gist.Tags)));
        }
        finally
        {
            Directory.Delete(shared, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task With_suggest_again_in_either_order_there_is_one_new_gist_and_one_suggestion_at_the_end(bool suggestionFirst)
    {
        var id = await SeedAsync();
        using var gate = new ManualResetEventSlim(false);
        _app.Llm.Returns(TagStories.Gist("How rye dough behaves.")).ReturnsTags("rye bread");
        if (suggestionFirst)
        {
            _app.Llm.ReturnsVerdictAfter(gate, "skip", "Of the old gist.").ReturnsVerdict("watch", "Of the new gist.");
            await _browser.SuggestAgainAsync(id, Ct);
            await _browser.ReprocessAsync(id, Ct);
        }
        else
        {
            _app.Llm.ReturnsVerdictAfter(gate, "watch", "Of the new gist.");
            await _browser.ReprocessAsync(id, Ct);
            await _browser.SuggestAgainAsync(id, Ct);
        }

        Assert.Equal(("pending", "The old reason."), ((await GistAsync(id)).ReprocessState, (await GistAsync(id)).Suggestion!.Reason));
        gate.Set();
        await UntilDoneAsync(id);

        var gist = await GistAsync(id);
        Assert.Equal(("How rye dough behaves.", "Of the new gist.", "ready"), (gist.Tldr, gist.Suggestion!.Reason, gist.SuggestionState));
        Assert.Equal(suggestionFirst ? 2 : 1, _app.Llm.Requests.Count(r => r.Task == "verdict"));
        Assert.Single(_app.Llm.Requests, r => r.Task == "gist");
    }

    [Fact]
    public async Task Pressed_twice_rated_and_submitted_again_meanwhile_it_is_made_once_and_the_rating_counts()
    {
        var id = await SeedAsync();
        using var gate = new ManualResetEventSlim(false);
        _app.Llm.Returns(TagStories.Gist("How rye dough behaves.")).ReturnsTagsAfter(gate, "rye bread");

        await _browser.ReprocessAsync(id, Ct);
        Assert.Equal(HttpStatusCode.Accepted, (await _browser.ReprocessAsync(id, Ct)).StatusCode);
        await _browser.RateAsync(id, "skip", Ct);
        Assert.Equal(id, await _browser.SubmitLinkAsync("https://youtu.be/" + Video, Ct).ItemIdAsync());
        gate.Set();
        await UntilDoneAsync(id);

        Assert.Equal(("How rye dough behaves.", "skip"), ((await GistAsync(id)).Tldr, (await GistAsync(id)).Rating!.Verdict));
        Assert.Single(await _browser.GetLibraryAsync(Ct));
        Assert.Equal(["gist", "verdict", "tags"], _app.Llm.Requests.Select(r => r.Task));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleted_meanwhile_it_is_gone_and_its_video_starts_afresh(bool rated)
    {
        var id = await SeedAsync();
        if (rated)
        {
            await _browser.RateAsync(id, "skip", Ct);
        }

        using var gate = new ManualResetEventSlim(false);
        _app.Llm.Returns(TagStories.Gist("Never seen.")).ReturnsTagsAfter(gate, "rye bread");
        await _browser.ReprocessAsync(id, Ct);
        while (_app.Llm.Requests.Count < 3)
        {
            await Task.Delay(10, Ct);
        }

        await _browser.DeleteGistAsync(id, Ct);
        gate.Set();
        var again = await _app.SubmitDoneAsync(_browser, Video, "Rye at home", "The next one.", Ct);

        Assert.NotEqual(id, again);
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/api/v1/items/{id}", Ct)).StatusCode);
        var gist = await GistAsync(again);
        Assert.Equal(("The next one.", "none", rated ? "skip" : null), (gist.Tldr, gist.ReprocessState, gist.Rating?.Verdict));
        Assert.Equal([again], (await _browser.GetLibraryAsync(Ct)).Select(i => i.Id));
    }

    [Fact]
    public async Task Nothing_is_made_again_that_nobody_asked_for()
    {
        var id = await SeedAsync(); // a gist without tags, from before this feature
        await GistAsync(id);
        await _browser.GetLibraryAsync(Ct);
        _app.Time.Advance(TimeSpan.FromDays(1));
        await Task.Delay(200, Ct);

        Assert.Empty(_app.Llm.Requests);
        Assert.Equal("none", (await GistAsync(id)).ReprocessState);
    }
}
