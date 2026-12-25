using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US3: verdicts that follow the owner's taste. How a page tells what they are based on is tested in Winnow.E2E.Tests/Interface/US1_ReadTests.cs.</summary>
public sealed class US3_FollowMyTasteTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US3_FollowMyTasteTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SeedAsync(string video, string title) => _app.SeedGistAsync(video, title, additions: [new(300, "an example", AdditionKind.Substance)], cancellationToken: Ct);

    private async Task RateAsync(string id, string verdict, string[]? reasons = null, string? words = null)
    {
        Assert.True((await _browser.RateAsync(id, verdict, Ct, reasons, words)).IsSuccessStatusCode);
        _app.Time.Advance(TimeSpan.FromSeconds(1));
    }

    private async Task<Winnow.Web.Api.Contracts.Gist> GistAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!;

    private async Task DescribeAsync(string text) => Assert.True(await _app.Services.GetRequiredService<TasteDescriptionService>().SaveAsync(text, Ct));

    private async Task SuggestAgainAsync(string id)
    {
        await _browser.SuggestAgainAsync(id, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
    }

    private async Task<string> ProcessNewAsync(string video)
    {
        _app.Captions.For(video, CaptionResult.Success(new CaptionContent(
            new VideoDetails("The new one", "A channel", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput("A gist.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", [new(300, "a proof", "substance")]));
        var id = await _browser.SubmitLinkAsync($"https://youtu.be/{video}", Ct).ItemIdAsync();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);
        return id;
    }

    private Winnow.Core.Llm.LlmRequest LastVerdictCall => _app.Llm.Requests.Last(r => r.Task == "verdict");

    [Fact]
    public async Task US3_S1_A_new_verdict_is_made_from_the_gist_with_what_watching_adds_the_description_and_the_ratings()
    {
        await RateAsync(await SeedAsync("aaaaaaaaaaa", "Rated first"), "skip", ["gist_was_enough"]);
        await RateAsync(await SeedAsync("bbbbbbbbbbb", "Rated second"), "watch");
        await DescribeAsync("Only proofs are worth my time.");

        await ProcessNewAsync("ccccccccccc");

        var call = LastVerdictCall;
        Assert.Contains("<taste>\nOnly proofs are worth my time.\n</taste>", call.SystemPrompt);
        Assert.Contains("A1 [300s] substance: a proof", call.UserContent);
        var lines = call.UserContent.Split('\n');
        Assert.Equal("Ratings:", lines[0]);
        Assert.StartsWith("- watch, suggested watch: Seed Channel, 10 min", lines[1]);
        Assert.StartsWith("- skip (the gist was enough), suggested watch: Seed Channel, 10 min", lines[2]);
    }

    [Fact]
    public async Task Another_description_can_turn_a_verdict_around_and_nothing_else_in_the_gist()
    {
        var id = await SeedAsync("aaaaaaaaaaa", "A talk");
        var items = _app.Services.GetRequiredService<IItemRepository>();
        var before = JsonSerializer.Serialize(await items.GetGistAsync(id, Ct));
        await DescribeAsync("Nothing is worth my time.");
        _app.Llm.ReturnsVerdict("skip", "As you said.");

        await SuggestAgainAsync(id);

        Assert.Equal(("skip", "As you said."), ((await GistAsync(id)).Suggestion!.Verdict, (await GistAsync(id)).Suggestion!.Reason));
        Assert.Equal(before, JsonSerializer.Serialize(await items.GetGistAsync(id, Ct)));
    }

    [Fact]
    public async Task US3_S3_A_suggestion_says_which_ratings_were_considered_and_whether_the_description_changed_since()
    {
        var first = await SeedAsync("aaaaaaaaaaa", "Rated first");
        var second = await SeedAsync("bbbbbbbbbbb", "Rated second");
        var third = await SeedAsync("ddddddddddd", "Rated third");
        await RateAsync(first, "skip");
        await RateAsync(second, "watch");
        await RateAsync(third, "skim");
        var id = await ProcessNewAsync("ccccccccccc");

        var suggestion = (await GistAsync(id)).Suggestion!;
        Assert.Equal([("Rated third", third), ("Rated second", second), ("Rated first", first)], suggestion.RatingsConsidered.Select(r => (r.Title, r.ItemId)));
        Assert.Equal((false, 0), (suggestion.TasteChangedSince, suggestion.RatingsRemovedSince));

        await DescribeAsync("Something new.");
        await _browser.DeleteGistAsync(second, Ct); // its rating is kept
        await _browser.RemoveRatingAsync(third, Ct);

        suggestion = (await GistAsync(id)).Suggestion!;
        Assert.Equal((true, 1), (suggestion.TasteChangedSince, suggestion.RatingsRemovedSince));
        Assert.Equal([("Rated second", null, "watch"), ("Rated first", first, "skip")], suggestion.RatingsConsidered.Select(r => (r.Title, r.ItemId, r.Verdict)));
    }

    [Fact]
    public async Task US3_S4_Without_ratings_and_with_the_default_description_there_is_a_verdict_all_the_same()
    {
        var id = await ProcessNewAsync("ccccccccccc");

        Assert.Contains(TasteText.Default[..80], LastVerdictCall.SystemPrompt);
        Assert.StartsWith("Kind of content: video", LastVerdictCall.UserContent);
        var suggestion = (await GistAsync(id)).Suggestion!;
        Assert.Equal("watch", suggestion.Verdict);
        Assert.Equal((true, 0, 0), (suggestion.WithAdditions, suggestion.RatingsConsidered.Count, suggestion.RatingsRemovedSince));
    }

    [Fact]
    public async Task US3_S6_An_items_own_rating_is_not_used_when_its_verdict_is_made_again_and_stays_as_it_is()
    {
        var id = await SeedAsync("aaaaaaaaaaa", "A talk");
        await RateAsync(id, "skip", ["not_my_interest"]);

        await SuggestAgainAsync(id);

        Assert.DoesNotContain("Ratings:", LastVerdictCall.UserContent);
        var rating = await _app.Services.GetRequiredService<ITasteRepository>().GetRatingAsync(id, Ct);
        Assert.Equal((Verdict.Skip, 1), (rating!.Verdict, rating.Reasons.Count));
    }

    [Fact]
    public async Task The_kept_rating_of_a_deleted_gist_is_still_learned_from()
    {
        var id = await SeedAsync("aaaaaaaaaaa", "Deleted later");
        await RateAsync(id, "skip");
        await _browser.DeleteGistAsync(id, Ct);

        await ProcessNewAsync("ccccccccccc");

        Assert.Contains("- skip, suggested watch: Seed Channel", LastVerdictCall.UserContent);
        Assert.Contains("TL;DR of Deleted later.", LastVerdictCall.UserContent);
    }

    [Fact]
    public async Task The_configured_limit_counts()
    {
        using var app = new WinnowAppFactory().WithSetting("Winnow:RatingLimit", "2");
        using var browser = app.CreateBrowser();
        foreach (var video in new[] { "aaaaaaaaaaa", "bbbbbbbbbbb", "ccccccccccc" })
        {
            await browser.RateAsync(await app.SeedGistAsync(video, additions: [], cancellationToken: Ct), "skip", Ct);
        }

        var id = await app.SeedGistAsync("ddddddddddd", additions: [], cancellationToken: Ct);
        await browser.SuggestAgainAsync(id, Ct);
        await app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Equal(2, app.Llm.Requests.Single().UserContent.Split("\n- skip").Length - 1);
    }

    [Fact]
    public async Task The_gist_step_gets_the_same_input_whatever_the_description_and_ratings_are()
    {
        await ProcessNewAsync("ccccccccccc");
        await RateAsync(await SeedAsync("aaaaaaaaaaa", "Rated"), "skip", words: "never again");
        await DescribeAsync("Only proofs are worth my time.");
        await ProcessNewAsync("ddddddddddd");

        var calls = _app.Llm.Requests.Where(r => r.Task == "gist").ToList();
        Assert.Equal(2, calls.Count);
        Assert.Equal((calls[0].SystemPrompt, calls[0].UserContent), (calls[1].SystemPrompt, calls[1].UserContent));
    }

    [Fact]
    public async Task A_suggestion_from_before_there_was_a_taste_says_so()
    {
        var id = await SeedAsync("aaaaaaaaaaa", "Made by v0.1.0");
        await using (var db = await _app.Services.GetRequiredService<IDbContextFactory<WinnowDbContext>>().CreateDbContextAsync(Ct))
        {
            await db.Suggestions.ExecuteUpdateAsync(set => set.SetProperty(s => s.TasteHash, (string?)null).SetProperty(s => s.WithAdditions, false), Ct); // as the upgrade leaves it
        }

        var suggestion = (await GistAsync(id)).Suggestion!;

        Assert.Equal((false, false, 0, 0), (suggestion.WithAdditions, suggestion.TasteChangedSince, suggestion.RatingsConsidered.Count, suggestion.RatingsRemovedSince));
    }
}
