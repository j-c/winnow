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

/// <summary>Spec 003 US4: read, correct, export and reset my taste.</summary>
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

    private Task<string> TastePageAsync() => _browser.PageAsync("/taste", Ct);

    private Task<HttpResponseMessage> PostAsync(string path, params (string Name, string Value)[] fields) =>
        _browser.PostFormAsync(path, fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)), cancellationToken: Ct);

    /// <summary>A rated item; each rating is a second later than the one before.</summary>
    private async Task<(string ItemId, string RatingId)> RatedAsync(string video, string title, string verdict = "Skip", params (string, string)[] more)
    {
        var id = await _app.SeedGistAsync(video, title, additions: [], cancellationToken: Ct);
        await _browser.TapAsync($"/items/{id}/rating", Ct, [("verdict", verdict), .. more]);
        if (more.Contains(("watched", "true")))
        {
            await _browser.TapAsync($"/items/{id}/watched", Ct, ("watched", "true")); // on a gist it is a tap of its own
        }

        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return (id, (await Taste.GetRatingAsync(id, Ct))!.Id);
    }

    [Fact]
    public async Task US4_S1_A_new_copy_has_the_default_description_and_no_ratings()
    {
        var page = await TastePageAsync();

        Assert.Contains(TasteText.Default, page.ReplaceLineEndings("\n"));
        Assert.Contains("This is the description that comes with Winnow.", page);
        Assert.Contains("None yet.", page);
        Assert.DoesNotContain("/taste/description/reset", page);
        Assert.DoesNotContain("/taste/ratings/clear", page);
        Assert.Contains("<a href=\"/taste\">Taste</a>", await _browser.PageAsync("/", Ct));
    }

    [Fact]
    public async Task US4_S2_What_I_save_is_used_by_the_next_verdict()
    {
        var saved = await PostAsync("/taste/description", ("text", "Only <proofs> & {ideas}."));
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        await _browser.TapAsync($"/items/{id}/suggestion", Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Equal((HttpStatusCode.Redirect, "/taste"), (saved.StatusCode, saved.Headers.Location!.OriginalString));
        Assert.Contains("<taste>\nOnly <proofs> & {ideas}.\n</taste>", _app.Llm.Requests.Single().SystemPrompt);
        var page = await TastePageAsync();
        Assert.Contains("Only <proofs> & {ideas}.</textarea>", page);
        Assert.DoesNotContain("This is the description that comes with Winnow.", page);
    }

    [Fact]
    public async Task Of_two_saves_the_last_one_counts()
    {
        await PostAsync("/taste/description", ("text", "First."));
        await PostAsync("/taste/description", ("text", "Second."));

        var page = await TastePageAsync();

        Assert.Contains("Second.</textarea>", page);
        Assert.DoesNotContain("First.", page);
    }

    [Theory]
    [InlineData("", "An empty description says nothing")]
    [InlineData("  \r\n ", "An empty description says nothing")]
    [InlineData(null, "That is too long")]
    public async Task What_cannot_be_saved_stays_in_the_field_and_the_way_back_to_the_default_is_offered(string? text, string message)
    {
        await PostAsync("/taste/description", ("text", "Mine."));
        text ??= new string('x', 4001);

        var response = await PostAsync("/taste/description", ("text", text));

        var page = await response.HtmlAsync(Ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, page);
        Assert.Contains("href=\"/taste/description/reset\"", page);
        Assert.Contains($"{text.Trim()}</textarea>", page);
        Assert.Contains("Mine.</textarea>", await TastePageAsync());
    }

    [Fact]
    public async Task US4_S3_A_reset_asks_first_and_leaves_the_ratings_alone()
    {
        await RatedAsync("aaaaaaaaaaa", "Rated");
        await PostAsync("/taste/description", ("text", "Mine."));

        var question = await _browser.PageAsync("/taste/description/reset", Ct);
        Assert.Contains("Go back to the default description?", question);
        Assert.Contains(TasteText.Default[..60], question);
        Assert.Contains("Mine.", await TastePageAsync());

        await PostAsync("/taste/description/reset");

        var page = await TastePageAsync();
        Assert.Contains("This is the description that comes with Winnow.", page);
        Assert.DoesNotContain("Mine.", page);
        Assert.Contains("Rated", page);
        Assert.Single(await Taste.ListRatingIdsAsync(Ct));
    }

    [Fact]
    public async Task US4_S4_Forgetting_all_ratings_asks_first_and_leaves_the_description_and_the_library_alone()
    {
        var (kept, _) = await RatedAsync("aaaaaaaaaaa", "In the library");
        var (deleted, _) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await PostAsync($"/items/{deleted}/delete");
        await PostAsync("/taste/description", ("text", "Mine."));

        Assert.Contains("all 2 ratings", await _browser.PageAsync("/taste/ratings/clear", Ct));
        Assert.Equal(2, (await Taste.ListRatingIdsAsync(Ct)).Count);

        await PostAsync("/taste/ratings/clear");

        var page = await TastePageAsync();
        Assert.Contains("None yet.", page);
        Assert.Contains("Mine.", page);
        Assert.Contains("Agree", await _browser.PageAsync($"/items/{kept}", Ct));
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(deleted, Ct));
    }

    [Fact]
    public async Task US4_S5_The_export_is_one_file_with_the_description_and_every_rating()
    {
        var (inLibrary, first) = await RatedAsync("aaaaaaaaaaa", "In the library", "Watch", ("reasons", "NeededTheDetail"), ("words", "Größe & \"Maß\""), ("watched", "true"));
        var (deleted, second) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await PostAsync($"/items/{deleted}/delete");
        await PostAsync("/taste/description", ("text", "Mine."));

        var response = await _browser.GetAsync("/taste/export", Ct);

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

        Assert.Contains("A better default.</textarea>", await browser.PageAsync("/taste", Ct));

        var taste = updated.Services.GetRequiredService<ITasteRepository>();
        await taste.SaveDescriptionAsync(TasteDescription.Create("Mine.", TasteText.Default, app.Time.GetUtcNow()), Ct);

        var page = await browser.PageAsync("/taste", Ct);
        Assert.Contains("Mine.</textarea>", page);
        Assert.Contains("has changed since you wrote yours", page);
        Assert.Contains("A better default.</p>", page);
    }

    [Fact]
    public async Task Ratings_are_listed_newest_first_with_a_way_to_each_gist_and_what_had_been_suggested()
    {
        var (first, _) = await RatedAsync("aaaaaaaaaaa", "The first", "Watch");
        var (second, _) = await RatedAsync("bbbbbbbbbbb", "The second", "Skip", ("reasons", "NotMyInterest"), ("words", "Not for me."), ("watched", "true"));
        await PostAsync($"/items/{first}/delete");

        var page = await TastePageAsync();

        Assert.InRange(page.IndexOf("The second", StringComparison.Ordinal), 1, page.IndexOf("The first", StringComparison.Ordinal));
        Assert.Contains($"href=\"/items/{second}\">The second</a>", page);
        Assert.Contains("href=\"https://www.youtube.com/watch?v=aaaaaaaaaaa\"", page);
        Assert.Contains("gist deleted", page);
        Assert.Contains("Winnow had suggested the same", page);
        Assert.Contains("Winnow had suggested: Worth watching", page);
        Assert.Contains("Not my interest · Watched", page);
        Assert.Contains("Not for me.</q>", page);
    }

    [Fact]
    public async Task Older_ratings_are_loaded_page_by_page_each_once_also_when_one_is_removed_meanwhile()
    {
        for (var i = 0; i < 45; i++)
        {
            await RatedAsync($"video{i:000000}", $"Number {i:00}.");
        }

        var seen = new List<string>();
        var page = await TastePageAsync();
        var pages = 1;
        while (true)
        {
            seen.AddRange(System.Text.RegularExpressions.Regex.Matches(page, "data-rating-id=\"(\\w+)\"").Select(m => m.Groups[1].Value));
            var next = System.Text.RegularExpressions.Regex.Match(page, "hx-get=\"(/taste/ratings\\?cursor=[^\"]+)\"");
            if (!next.Success)
            {
                break;
            }

            await Taste.ForgetRatingAsync(seen[^1], Ct); // the one that the cursor points at
            page = await _browser.PageAsync(next.Groups[1].Value, Ct);
            pages++;
        }

        Assert.Equal((45, 45, 3), (seen.Count, seen.Distinct().Count(), pages));
    }

    [Fact]
    public async Task A_page_marker_that_Winnow_did_not_make_is_refused_and_none_leads_to_the_taste_page()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _browser.GetAsync("/taste/ratings?cursor=nonsense", Ct)).StatusCode);
        Assert.Equal("/taste", (await _browser.GetAsync("/taste/ratings", Ct)).Headers.Location!.OriginalString);
        Assert.Equal("/taste", (await _browser.GetAsync("/taste/description", Ct)).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_rating_of_a_deleted_gist_can_be_corrected()
    {
        var (id, rating) = await RatedAsync("aaaaaaaaaaa", "Deleted later", "Skip", ("words", "Old words"));
        await PostAsync($"/items/{id}/delete");

        var form = await _browser.PageAsync($"/taste/ratings/{rating}", Ct);
        Assert.Contains("Deleted later", form);
        Assert.Contains("You deleted this gist and kept your rating.", form);
        Assert.Contains("Old words</textarea>", form);

        var response = await PostAsync($"/taste/ratings/{rating}", ("verdict", "Watch"), ("reasons", "NeededTheDetail"), ("words", "New words"), ("watched", "true"));

        Assert.Equal("/taste", response.Headers.Location!.OriginalString);
        var rated = Assert.Single(await Taste.ListRatedAsync([rating], Ct));
        Assert.Equal((Verdict.Watch, "New words", true), (rated.Rating.Verdict, rated.Rating.Words, rated.Item.WatchedAt is not null));
        Assert.Equal([RatingReason.NeededTheDetail], rated.Rating.Reasons);
        Assert.NotNull(rated.Answered);
        Assert.NotNull(rated.Item.RemovedAt);

        // Everything can be taken back, the watched mark too.
        await PostAsync($"/taste/ratings/{rating}", ("verdict", "Watch"));
        rated = Assert.Single(await Taste.ListRatedAsync([rating], Ct));
        Assert.Equal((0, null, null), (rated.Rating.Reasons.Count, rated.Rating.Words, rated.Item.WatchedAt));
    }

    [Fact]
    public async Task Removing_a_rating_leaves_a_gist_in_the_library_and_deletes_what_was_kept_of_a_deleted_one()
    {
        var (there, first) = await RatedAsync("aaaaaaaaaaa", "In the library");
        var (deleted, second) = await RatedAsync("bbbbbbbbbbb", "Deleted");
        await PostAsync($"/items/{deleted}/delete");

        Assert.Equal("/taste", (await PostAsync($"/taste/ratings/{first}?handler=Remove", ("verdict", "Skip"))).Headers.Location!.OriginalString);
        await PostAsync($"/taste/ratings/{second}?handler=Remove", ("verdict", "Skip"));

        Assert.Empty(await Taste.ListRatingIdsAsync(Ct));
        Assert.Equal(HttpStatusCode.OK, (await _browser.GetAsync($"/items/{there}", Ct)).StatusCode);
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(deleted, Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/taste/ratings/{second}?handler=Remove")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_rating_is_404_and_a_nonsensical_correction_400()
    {
        var (_, rating) = await RatedAsync("aaaaaaaaaaa", "Rated");
        const string unknown = "/taste/ratings/01JD0000000000000000000000";

        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync(unknown, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(unknown, ("verdict", "Skip"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync($"/taste/ratings/{rating}", ("verdict", "Maybe"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync($"/taste/ratings/{rating}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync($"/taste/ratings/{rating}", ("verdict", "Skip"), ("words", new string('x', 1001)))).StatusCode);
    }
}
