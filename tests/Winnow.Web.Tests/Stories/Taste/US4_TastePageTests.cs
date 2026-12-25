using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US4: read, correct, export and reset my taste. How the pages do it is tested in Winnow.E2E.Tests/Interface/US5_TasteTests.cs.</summary>
public sealed class US4_TastePageTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US4_TastePageTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ITasteRepository Taste => _app.Services.GetRequiredService<ITasteRepository>();

    private Task<Winnow.Web.Api.Contracts.Description> DescriptionAsync() => _browser.GetDescriptionAsync(Ct);

    private Task<Winnow.Web.Api.Contracts.RatingPage> RatingsAsync() => _browser.GetRatingsAsync(Ct);

    private Task<HttpResponseMessage> CorrectAsync(string ratingId, object body) => _browser.CallAsync(HttpMethod.Put, $"/taste/ratings/{ratingId}", body, Ct);

    private Task<HttpResponseMessage> RemoveAsync(string ratingId) => _browser.CallAsync(HttpMethod.Delete, $"/taste/ratings/{ratingId}", cancellationToken: Ct);

    /// <summary>A rated item; each rating is a second later than the one before.</summary>
    private async Task<(string ItemId, string RatingId)> RatedAsync(string video, string title, string verdict = "skip", string[]? reasons = null, string? words = null, bool watched = false)
    {
        var id = await _app.SeedGistAsync(video, title, additions: [], cancellationToken: Ct);
        await _browser.RateAsync(id, verdict, Ct, reasons, words);
        if (watched)
        {
            await _browser.SetWatchedAsync(id, true, Ct); // on a gist it is a tap of its own
        }

        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return (id, (await Taste.GetRatingAsync(id, Ct))!.Id);
    }

    [Fact]
    public async Task US4_S1_A_new_copy_has_the_default_description_and_no_ratings()
    {
        var description = await DescriptionAsync();
        var ratings = await RatingsAsync();

        Assert.Equal((TasteText.Default, true, false), (description.Text, description.IsDefault, description.DefaultChanged));
        Assert.Equal((0, 0, null), (ratings.Ratings.Count, ratings.Total, ratings.NextCursor));
    }

    [Fact]
    public async Task US4_S2_What_I_save_is_used_by_the_next_verdict()
    {
        var saved = await _browser.DescribeAsync("Only <proofs> & {ideas}.", Ct);
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        await _browser.SuggestAgainAsync(id, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Contains("<taste>\nOnly <proofs> & {ideas}.\n</taste>", _app.Llm.Requests.Single().SystemPrompt);
        var description = await DescriptionAsync();
        Assert.Equal(("Only <proofs> & {ideas}.", false), (description.Text, description.IsDefault));
    }

    [Fact]
    public async Task Of_two_saves_the_last_one_counts()
    {
        await _browser.DescribeAsync("First.", Ct);
        await _browser.DescribeAsync("Second.", Ct);

        Assert.Equal("Second.", (await DescriptionAsync()).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \r\n ")]
    [InlineData(null)]
    public async Task What_cannot_be_saved_is_refused_and_the_last_text_stays(string? text)
    {
        await _browser.DescribeAsync("Mine.", Ct);

        var response = await _browser.DescribeAsync(text ?? new string('x', 4001), Ct);

        Assert.Equal((HttpStatusCode.BadRequest, "invalid_request"), (response.StatusCode, await response.ProblemCodeAsync(Ct)));
        Assert.Equal("Mine.", (await DescriptionAsync()).Text);
    }

    [Fact]
    public async Task US4_S3_A_reset_leaves_the_ratings_alone()
    {
        await RatedAsync("aaaaaaaaaaa", "Rated");
        await _browser.DescribeAsync("Mine.", Ct);
        Assert.Equal(TasteText.Default, (await DescriptionAsync()).DefaultText); // what a page shows when it asks

        await _browser.CallAsync(HttpMethod.Delete, "/taste/description", cancellationToken: Ct);

        var description = await DescriptionAsync();
        Assert.Equal((TasteText.Default, true), (description.Text, description.IsDefault));
        Assert.Equal("Rated", Assert.Single((await RatingsAsync()).Ratings).Title);
    }

    [Fact]
    public async Task US4_S4_Forgetting_all_ratings_leaves_the_description_and_the_library_alone()
    {
        var (kept, _) = await RatedAsync("aaaaaaaaaaa", "In the library");
        var (deleted, _) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await _browser.DeleteGistAsync(deleted, Ct);
        await _browser.DescribeAsync("Mine.", Ct);
        Assert.Equal(2, (await RatingsAsync()).Total); // what a page names when it asks

        await _browser.CallAsync(HttpMethod.Delete, "/taste/ratings", cancellationToken: Ct);

        Assert.Equal(0, (await RatingsAsync()).Total);
        Assert.Equal("Mine.", (await DescriptionAsync()).Text);
        Assert.Null((await _browser.GetItemAsync(kept, Ct)).Gist!.Rating);
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(deleted, Ct));
    }

    [Fact]
    public async Task US4_S5_The_export_is_one_file_with_the_description_and_every_rating()
    {
        var (inLibrary, first) = await RatedAsync("aaaaaaaaaaa", "In the library", "watch", ["needed_the_detail"], "Größe & \"Maß\"", watched: true);
        var (deleted, second) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await _browser.DeleteGistAsync(deleted, Ct);
        await _browser.DescribeAsync("Mine.", Ct);

        var response = await _browser.GetAsync("/api/v1/taste/export", Ct);

        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(("attachment", $"winnow-taste-{_app.Time.GetUtcNow():yyyy-MM-dd}.json"), (response.Content.Headers.ContentDisposition!.DispositionType, response.Content.Headers.ContentDisposition.FileName));
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Größe & \\\"Maß\\\"", text); // readable, not escaped
        var file = JsonDocument.Parse(text).RootElement;
        Assert.Equal(("winnow-taste", 1, "Mine.", false), (
            file.GetProperty("format").GetString(), file.GetProperty("version").GetInt32(),
            file.GetProperty("description").GetProperty("text").GetString(), file.GetProperty("description").GetProperty("isDefault").GetBoolean()));
        var ratings = file.GetProperty("ratings").EnumerateArray().ToList();
        Assert.Equal([second, first], ratings.Select(r => r.GetProperty("id").GetString()));
        Assert.Equal([true, false], ratings.Select(r => r.GetProperty("source").GetProperty("gistDeleted").GetBoolean()));
        Assert.Equal(60, ratings[0].GetProperty("captions").GetProperty("segments").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, ratings[1].GetProperty("captions").ValueKind);
        Assert.True(ratings[1].GetProperty("watched").GetBoolean());
        Assert.Equal(TasteText.Default, ratings[1].GetProperty("suggestions")[0].GetProperty("tasteDescription").GetString());
        Assert.NotEqual(inLibrary, deleted);
    }

    [Fact]
    public async Task US4_S6_When_the_default_changes_my_text_stays_and_I_can_read_the_new_one()
    {
        using var app = new WinnowAppFactory();
        using var updated = app.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.Replace(ServiceDescriptor.Singleton(p =>
            new TasteDescriptionService(p.GetRequiredService<ITasteRepository>(), p.GetRequiredService<TimeProvider>(), "A better default.")))));
        using var browser = updated.CreateClient();

        Assert.Equal("A better default.", (await browser.GetDescriptionAsync(Ct)).Text);

        var taste = updated.Services.GetRequiredService<ITasteRepository>();
        await taste.SaveDescriptionAsync(TasteDescription.Create("Mine.", TasteText.Default, app.Time.GetUtcNow()), Ct);

        var description = await browser.GetDescriptionAsync(Ct);
        Assert.Equal(("Mine.", true, "A better default."), (description.Text, description.DefaultChanged, description.DefaultText));
    }

    [Fact]
    public async Task Ratings_are_listed_newest_first_with_a_way_to_each_gist_and_what_had_been_suggested()
    {
        var (first, _) = await RatedAsync("aaaaaaaaaaa", "The first", "watch");
        var (second, _) = await RatedAsync("bbbbbbbbbbb", "The second", "skip", ["not_my_interest"], "Not for me.", watched: true);
        await _browser.DeleteGistAsync(first, Ct);

        var ratings = (await RatingsAsync()).Ratings;

        Assert.Equal([("The second", second, "skip"), ("The first", null, "watch")], ratings.Select(r => (r.Title, r.ItemId, r.Verdict)));
        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa", ratings[1].VideoUrl);
        Assert.All(ratings, r => Assert.Equal("watch", r.Suggested!.Verdict));
        Assert.Equal(["not_my_interest"], ratings[0].Reasons);
        Assert.Equal((true, "Not for me."), (ratings[0].Watched, ratings[0].Words));
    }

    [Fact]
    public async Task Older_ratings_are_loaded_page_by_page_each_once_also_when_one_is_removed_meanwhile()
    {
        for (var i = 0; i < 45; i++)
        {
            await RatedAsync($"video{i:000000}", $"Number {i:00}.");
        }

        var seen = new List<string>();
        var page = await RatingsAsync();
        var pages = 1;
        while (true)
        {
            seen.AddRange(page.Ratings.Select(r => r.Id));
            if (page.NextCursor is null)
            {
                break;
            }

            await Taste.ForgetRatingAsync(seen[^1], Ct); // the one that the cursor points at
            page = await _browser.GetRatingsAsync(Ct, page.NextCursor);
            pages++;
        }

        Assert.Equal((45, 45, 3), (seen.Count, seen.Distinct().Count(), pages));
    }

    [Fact]
    public async Task The_rating_of_a_deleted_gist_can_be_corrected()
    {
        var (id, rating) = await RatedAsync("aaaaaaaaaaa", "Deleted later", "skip", words: "Old words");
        await _browser.DeleteGistAsync(id, Ct);

        var kept = Assert.Single((await RatingsAsync()).Ratings);
        Assert.Equal((rating, null, "Deleted later", "TL;DR of Deleted later.", "Old words"), (kept.Id, kept.ItemId, kept.Title, kept.Tldr, kept.Words));

        var response = await CorrectAsync(rating, new { verdict = "watch", reasons = new[] { "needed_the_detail" }, words = "New words", watched = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rated = Assert.Single(await Taste.ListRatedAsync([rating], Ct));
        Assert.Equal((Verdict.Watch, "New words", true), (rated.Rating.Verdict, rated.Rating.Words, rated.Item.WatchedAt is not null));
        Assert.Equal([RatingReason.NeededTheDetail], rated.Rating.Reasons);
        Assert.NotNull(rated.Answered);
        Assert.NotNull(rated.Item.RemovedAt);

        // Everything can be taken back, the watched mark too.
        await CorrectAsync(rating, new { verdict = "watch", watched = false });
        rated = Assert.Single(await Taste.ListRatedAsync([rating], Ct));
        Assert.Equal((0, null, null), (rated.Rating.Reasons.Count, rated.Rating.Words, rated.Item.WatchedAt));
    }

    [Fact]
    public async Task Removing_a_rating_leaves_a_gist_in_the_library_and_deletes_what_was_kept_of_a_deleted_one()
    {
        var (there, first) = await RatedAsync("aaaaaaaaaaa", "In the library");
        var (deleted, second) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await _browser.DeleteGistAsync(deleted, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(first)).StatusCode);
        await RemoveAsync(second);

        Assert.Empty(await Taste.ListRatingIdsAsync(Ct));
        Assert.Equal(there, Assert.Single(await _browser.GetLibraryAsync(Ct)).Id);
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(deleted, Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await RemoveAsync(second)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_rating_is_404_and_a_nonsensical_correction_400()
    {
        var (_, rating) = await RatedAsync("aaaaaaaaaaa", "Rated");
        const string unknown = "01JD0000000000000000000000";

        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/api/v1/taste/ratings/{unknown}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CorrectAsync(unknown, new { verdict = "skip" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(rating, new { verdict = "maybe" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(rating, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CorrectAsync(rating, new { verdict = "skip", words = new string('x', 1001) })).StatusCode);
    }
}
