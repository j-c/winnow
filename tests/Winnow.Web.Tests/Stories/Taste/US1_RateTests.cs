using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US1: say what the verdict should have been. How a page asks for it is tested in Winnow.E2E.Tests/Interface/US1_RateTests.cs.</summary>
public sealed class US1_RateTests : IDisposable
{
    private const string Video = "aaaaaaaaaaa";
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US1_RateTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SeedAsync(string verdict = "skip", string video = Video, string title = "A seeded talk") =>
        _app.SeedGistAsync(video, title, additions: [], verdict: verdict, reason: "What Winnow thought.", cancellationToken: Ct);

    private ITasteRepository Taste => _app.Services.GetRequiredService<ITasteRepository>();

    private async Task<Winnow.Web.Api.Contracts.Gist> GistAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!;

    private void ScriptProcessing(string tldr)
    {
        _app.Captions.For(Video, CaptionResult.Success(new CaptionContent(
            new VideoDetails("Seen before", "A channel", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput(tldr, [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
    }

    [Fact]
    public async Task US1_S1_Agreeing_needs_only_the_verdict_and_answers_the_suggestion_on_the_screen()
    {
        var id = await SeedAsync("skip");
        var shown = (await GistAsync(id)).Suggestion!;

        var response = await _browser.RateAsync(id, shown.Verdict, Ct, suggestionId: shown.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("skip", (await GistAsync(id)).Rating!.Verdict);
        var rating = (await Taste.GetRatingAsync(id, Ct))!;
        Assert.Equal((Verdict.Skip, shown.Id), (rating.Verdict, rating.SuggestionId));
    }

    [Fact]
    public async Task US1_S2_A_correction_is_shown_as_the_owners_and_the_suggestion_can_still_be_read()
    {
        var id = await SeedAsync("skip");

        await _browser.RateAsync(id, "watch", Ct);

        var gist = await GistAsync(id);
        Assert.Equal("watch", gist.Rating!.Verdict);
        Assert.Equal(("skip", "What Winnow thought."), (gist.Suggestion!.Verdict, gist.Suggestion.Reason));
    }

    [Fact]
    public async Task US1_S3_Reasons_are_kept_when_given_and_not_needed()
    {
        var id = await SeedAsync("watch");
        await _browser.RateAsync(id, "skip", Ct);
        Assert.Empty((await Taste.GetRatingAsync(id, Ct))!.Reasons);

        await _browser.RateAsync(id, "skip", Ct, ["gist_was_enough", "entertainment_only"], " Just <b>padding</b>. ");

        var rating = (await Taste.GetRatingAsync(id, Ct))!;
        Assert.Equal([RatingReason.GistWasEnough, RatingReason.EntertainmentOnly], rating.Reasons);
        Assert.Equal("Just <b>padding</b>.", rating.Words);
        var shown = (await GistAsync(id)).Rating!;
        Assert.Equal("Just <b>padding</b>.", shown.Words);
        Assert.Equal(["gist_was_enough", "entertainment_only"], shown.Reasons);
    }

    [Fact]
    public async Task US1_S4_A_rating_can_be_changed_and_removed_everywhere()
    {
        var id = await SeedAsync("skip");
        await _browser.RateAsync(id, "watch", Ct);
        await _browser.RateAsync(id, "skim", Ct);
        Assert.Equal("skim", Assert.Single(await _browser.GetLibraryAsync(Ct)).OwnersVerdict);

        var response = await _browser.RemoveRatingAsync(id, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await GistAsync(id)).Rating);
        var row = Assert.Single(await _browser.GetLibraryAsync(Ct));
        Assert.Equal((null, "skip"), (row.OwnersVerdict, row.Verdict));
    }

    [Fact]
    public async Task US1_S5_A_gist_from_before_can_be_rated_like_any_other()
    {
        var id = await _app.SeedGistAsync(Video, additions: null, cancellationToken: Ct);

        await _browser.RateAsync(id, "skip", Ct);

        Assert.Equal("skip", (await GistAsync(id)).Rating!.Verdict);
    }

    [Fact]
    public async Task US1_S6_The_library_shows_the_owners_verdict_and_keeps_its_order_and_number()
    {
        await SeedAsync("watch", "aaaaaaaaaaa", "Oldest");
        var middle = await SeedAsync("skip", "bbbbbbbbbbb", "Middle");
        await SeedAsync("skip", "ccccccccccc", "Newest");

        await _browser.RateAsync(middle, "watch", Ct);

        Assert.Equal(
            [("Newest", "skip", null), ("Middle", "skip", "watch"), ("Oldest", "watch", null)],
            (await _browser.GetLibraryAsync(Ct)).Select(i => (i.Video.Title, i.Verdict, i.OwnersVerdict)));
    }

    [Fact]
    public async Task US1_S7_Opening_the_video_before_or_after_rating_makes_it_a_rating_of_something_watched()
    {
        var before = await SeedAsync(video: "aaaaaaaaaaa");
        var after = await SeedAsync(video: "bbbbbbbbbbb");
        var never = await SeedAsync(video: "ccccccccccc");
        await _browser.SetWatchedAsync(before, true, Ct);
        foreach (var id in new[] { before, after, never })
        {
            await _browser.RateAsync(id, "skip", Ct);
        }

        await _browser.SetWatchedAsync(after, true, Ct);

        Assert.True((await GistAsync(before)).Rating!.Watched);
        Assert.True((await GistAsync(after)).Rating!.Watched);
        Assert.False((await GistAsync(never)).Rating!.Watched);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task US1_S8_Deleting_keeps_the_rating_unless_the_owner_chooses_otherwise(bool forget)
    {
        var id = await SeedAsync("skip");
        await _browser.RateAsync(id, "watch", Ct);

        var response = await _browser.DeleteGistAsync(id, Ct, forget);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/api/v1/items/{id}", Ct)).StatusCode);
        Assert.Empty(await _browser.GetLibraryAsync(Ct));
        Assert.Equal(!forget, await Taste.GetRatingAsync(id, Ct) is not null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task US1_S9_A_resubmitted_video_shows_the_kept_rating(bool verdictWorks)
    {
        var old = await SeedAsync("skip");
        await _browser.RateAsync(old, "watch", Ct, ["needed_the_detail"]);
        await _browser.DeleteGistAsync(old, Ct);
        ScriptProcessing("The new gist.");
        if (verdictWorks)
        {
            _app.Llm.ReturnsVerdict("skim", "The new reason.", jumpTo: "K1");
        }
        else
        {
            _app.Llm.FailsVerdict(Winnow.Core.Llm.LlmErrorKind.InvalidOutput);
        }

        var id = await _browser.SubmitLinkAsync($"https://youtu.be/{Video}", Ct).ItemIdAsync();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);

        Assert.NotEqual(old, id);
        var gist = await GistAsync(id);
        Assert.Equal("The new gist.", gist.Tldr);
        Assert.Equal("watch", gist.Rating!.Verdict);
        Assert.Equal(["needed_the_detail"], gist.Rating.Reasons);
        Assert.Equal(verdictWorks ? "The new reason." : null, gist.Suggestion?.Reason);
        Assert.Equal(verdictWorks ? "ready" : "failed", gist.SuggestionState);
    }

    [Fact]
    public async Task A_gist_without_a_suggestion_can_be_rated_and_there_is_nothing_to_agree_with()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], verdict: null, cancellationToken: Ct);
        Assert.Null((await GistAsync(id)).Suggestion);

        await _browser.RateAsync(id, "skim", Ct);

        Assert.Null((await Taste.GetRatingAsync(id, Ct))!.SuggestionId);
    }

    [Fact]
    public async Task A_rating_given_while_a_new_suggestion_is_made_answers_the_one_that_was_on_the_screen()
    {
        var id = await SeedAsync("skip");
        var shown = (await GistAsync(id)).Suggestion!.Id;
        _app.Llm.ReturnsVerdict("watch", "The new reason.");
        await _browser.SuggestAgainAsync(id, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        await _browser.RateAsync(id, "skip", Ct, suggestionId: shown);

        var rating = (await Taste.GetRatingAsync(id, Ct))!;
        Assert.Equal(shown, rating.SuggestionId);
        Assert.Equal("What Winnow thought.", (await Taste.GetSuggestionByIdAsync(shown, Ct))!.Reason);
        Assert.Equal("The new reason.", (await GistAsync(id)).Suggestion!.Reason);
    }

    [Fact]
    public async Task Reading_opening_and_deleting_never_make_a_rating()
    {
        var id = await SeedAsync();
        await _browser.GetLibraryAsync(Ct);
        await _browser.GetItemAsync(id, Ct);
        await _browser.SetWatchedAsync(id, true, Ct);
        Assert.Null(await Taste.GetRatingAsync(id, Ct));

        await _browser.DeleteGistAsync(id, Ct);

        Assert.Null(await Taste.GetRatingAsync(id, Ct));
    }

    [Fact]
    public async Task What_is_no_rating_is_refused()
    {
        var id = await SeedAsync();
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var failed = await _browser.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct).ItemIdAsync();
        await _app.WaitForItemAsync(failed, i => i.Status == ItemStatus.Failed, Ct);

        async Task<HttpStatusCode> Rate(string item, object body) => (await _browser.CallAsync(HttpMethod.Put, $"/items/{item}/rating", body, Ct)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id, new { }));
        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id, new { verdict = "maybe" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id, new { verdict = "skip", words = new string('x', 501) }));
        Assert.Equal(HttpStatusCode.Conflict, await Rate(failed, new { verdict = "skip" }));
        Assert.Equal(HttpStatusCode.NotFound, await Rate("01JD0000000000000000000000", new { verdict = "skip" }));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.RemoveRatingAsync("01JD0000000000000000000000", Ct)).StatusCode);
    }
}
