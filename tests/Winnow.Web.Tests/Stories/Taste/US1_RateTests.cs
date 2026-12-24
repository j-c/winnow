using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US1: say what the verdict should have been.</summary>
public sealed partial class US1_RateTests : IDisposable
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

    [GeneratedRegex("name=\"suggestionId\" value=\"([0-9A-Z]{26})\"")]
    private static partial Regex SuggestionId();

    private void ScriptProcessing(string tldr)
    {
        _app.Captions.For(Video, CaptionResult.Success(new CaptionContent(
            new VideoDetails("Seen before", "A channel", null, 600, null, null), "en", TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput(tldr, [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
    }

    [Fact]
    public async Task US1_S1_Agreeing_is_one_tap_and_stays_on_the_gist()
    {
        var id = await SeedAsync("skip");
        var page = await _browser.PageAsync($"/items/{id}", Ct);
        Assert.Matches("(?s)value=\"Skip\"[^>]*>Agree<.*>Should be Watch<.*>Should be Skim<", page);

        var response = await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skip"), ("suggestionId", SuggestionId().Match(page).Groups[1].Value));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fragment = await response.HtmlAsync(Ct);
        Assert.StartsWith("<aside class=\"verdict\"", fragment.TrimStart());
        Assert.Contains("You said: <strong>Safe to skip</strong>", fragment);
        Assert.Equal(Verdict.Skip, (await Taste.GetRatingAsync(id, Ct))!.Verdict);
    }

    [Fact]
    public async Task US1_S2_A_correction_is_shown_as_the_owners_and_the_suggestion_can_still_be_read()
    {
        var id = await SeedAsync("skip");

        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Watch"));

        var page = await _browser.PageAsync($"/items/{id}", Ct);
        Assert.Contains("You said: <strong>Worth watching</strong>", page);
        Assert.Contains("Suggestion: <strong>Safe to skip</strong>", page);
        Assert.Contains("What Winnow thought.", page);
        Assert.Matches("value=\"Watch\"[^>]*aria-pressed=\"true\"", page);
    }

    [Fact]
    public async Task US1_S3_Reasons_are_kept_when_given_and_not_needed()
    {
        var id = await SeedAsync("watch");
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skip"));
        Assert.Empty((await Taste.GetRatingAsync(id, Ct))!.Reasons);

        // What the form sends when a reason changes: everything that is on the screen, and no button.
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("current", "Skip"), ("reasons", "GistWasEnough"), ("reasons", "EntertainmentOnly"), ("words", " Just <b>padding</b>. "));

        var rating = (await Taste.GetRatingAsync(id, Ct))!;
        Assert.Equal([RatingReason.GistWasEnough, RatingReason.EntertainmentOnly], rating.Reasons);
        Assert.Equal("Just <b>padding</b>.", rating.Words);
        var raw = await _browser.GetStringAsync($"/items/{id}", Ct);
        Assert.Contains("Just &lt;b&gt;padding&lt;/b&gt;.", raw);
        Assert.Equal(2, Regex.Count(raw, "name=\"reasons\"[^>]*checked"));
    }

    [Fact]
    public async Task US1_S4_A_rating_can_be_changed_and_removed_everywhere()
    {
        var id = await SeedAsync("skip");
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Watch"));
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skim"));
        Assert.Contains("You: Worth skimming", await _browser.PageAsync("/", Ct));

        var response = await _browser.TapAsync($"/items/{id}/rating/remove", Ct);

        Assert.Contains(">Agree<", await response.HtmlAsync(Ct));
        Assert.DoesNotContain("You said", await _browser.PageAsync($"/items/{id}", Ct));
        var library = await _browser.PageAsync("/", Ct);
        Assert.DoesNotContain("You:", library);
        Assert.Contains("Safe to skip", library);
    }

    [Fact]
    public async Task US1_S5_A_gist_from_before_can_be_rated_like_any_other()
    {
        var id = await _app.SeedGistAsync(Video, additions: null, cancellationToken: Ct);

        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skip"));

        Assert.Contains("You said", await _browser.PageAsync($"/items/{id}", Ct));
    }

    [Fact]
    public async Task US1_S6_The_library_shows_the_owners_verdict_and_keeps_its_order_and_number()
    {
        await SeedAsync("watch", "aaaaaaaaaaa", "Oldest");
        var middle = await SeedAsync("skip", "bbbbbbbbbbb", "Middle");
        await SeedAsync("skip", "ccccccccccc", "Newest");
        static string[] Titles(string html) => [.. Regex.Matches(html, "class=\"row-title\"[^>]*>([^<]*)<").Select(m => m.Groups[1].Value)];
        var before = Titles(await _browser.PageAsync("/", Ct));

        await _browser.TapAsync($"/items/{middle}/rating", Ct, ("verdict", "Watch"));

        var library = await _browser.PageAsync("/", Ct);
        Assert.Equal(["Newest", "Middle", "Oldest"], before);
        Assert.Equal(before, Titles(library));
        Assert.Equal(1, Regex.Count(library, "You: Worth watching"));
        Assert.Equal(1, Regex.Count(library, "Safe to skip"));
    }

    [Fact]
    public async Task US1_S7_Opening_the_video_before_or_after_rating_makes_it_a_rating_of_something_watched()
    {
        var before = await SeedAsync(video: "aaaaaaaaaaa");
        var after = await SeedAsync(video: "bbbbbbbbbbb");
        var never = await SeedAsync(video: "ccccccccccc");
        await _browser.TapAsync($"/items/{before}/watched", Ct, ("watched", "true"));
        foreach (var id in new[] { before, after, never })
        {
            await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skip"));
        }

        await _browser.TapAsync($"/items/{after}/watched", Ct, ("watched", "true"));

        Assert.Matches("data-watched=\"[^\"]*\"[^>]*checked|checked[^>]*data-watched", await _browser.PageAsync($"/items/{before}", Ct));
        Assert.Matches("data-watched=\"[^\"]*\"[^>]*checked|checked[^>]*data-watched", await _browser.PageAsync($"/items/{after}", Ct));
        Assert.DoesNotMatch("data-watched=\"[^\"]*\"[^>]*checked|checked[^>]*data-watched", await _browser.PageAsync($"/items/{never}", Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task US1_S8_Deleting_says_that_the_rating_is_kept_and_does_what_the_owner_chooses(bool forget)
    {
        var id = await SeedAsync("skip");
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Watch"));

        var ask = await _browser.PageAsync($"/items/{id}/delete", Ct);
        Assert.Contains("Your rating is kept", ask);
        Assert.Contains("Forget my rating as well", ask);
        Assert.DoesNotMatch("name=\"forget\"[^>]*checked", ask);
        var response = await _browser.PostFormAsync($"/items/{id}/delete", forget ? [new("forget", "true")] : [], cancellationToken: Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/items/{id}", Ct)).StatusCode);
        Assert.DoesNotContain("A seeded talk", await _browser.PageAsync("/", Ct));
        Assert.Equal(!forget, await Taste.GetRatingAsync(id, Ct) is not null);
    }

    [Fact]
    public async Task US1_S8_Deleting_a_gist_that_is_not_rated_says_nothing_about_ratings()
    {
        var id = await SeedAsync();

        var ask = await _browser.PageAsync($"/items/{id}/delete", Ct);

        Assert.DoesNotContain("rating", ask);
        Assert.Contains("This removes the gist and its transcript", ask);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task US1_S9_A_resubmitted_video_shows_the_kept_rating(bool verdictWorks)
    {
        var old = await SeedAsync("skip");
        await _browser.TapAsync($"/items/{old}/rating", Ct, ("verdict", "Watch"), ("reasons", "NeededTheDetail"));
        await _browser.PostFormAsync($"/items/{old}/delete", [], cancellationToken: Ct);
        ScriptProcessing("The new gist.");
        if (verdictWorks)
        {
            _app.Llm.ReturnsVerdict("skim", "The new reason.", jumpTo: "K1");
        }
        else
        {
            _app.Llm.FailsVerdict(Winnow.Core.Llm.LlmErrorKind.InvalidOutput);
        }

        var id = (await _browser.SubmitLinkAsync($"https://youtu.be/{Video}", Ct)).ItemIdFromRedirect();
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);

        Assert.NotEqual(old, id);
        var page = await _browser.PageAsync($"/items/{id}", Ct);
        Assert.Contains("The new gist.", page);
        Assert.Contains("You said: <strong>Worth watching</strong>", page);
        Assert.Matches("value=\"NeededTheDetail\"[^>]*checked", page);
        Assert.DoesNotContain("What Winnow thought.", page);
        Assert.Contains(verdictWorks ? "The new reason." : "Winnow could not make a suggestion.", page);
    }

    [Fact]
    public async Task A_gist_without_a_suggestion_can_be_rated_and_there_is_nothing_to_agree_with()
    {
        var id = await _app.SeedGistAsync(Video, additions: [], verdict: null, cancellationToken: Ct);

        var page = await _browser.PageAsync($"/items/{id}", Ct);
        Assert.DoesNotContain(">Agree<", page);
        Assert.Matches("(?s)>Watch</button>.*>Skim</button>.*>Skip</button>", page);
        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skim"));

        Assert.Null((await Taste.GetRatingAsync(id, Ct))!.SuggestionId);
    }

    [Fact]
    public async Task A_rating_given_while_a_new_suggestion_is_made_answers_the_one_that_was_on_the_screen()
    {
        var id = await SeedAsync("skip");
        var shown = SuggestionId().Match(await _browser.PageAsync($"/items/{id}", Ct)).Groups[1].Value;
        _app.Llm.ReturnsVerdict("watch", "The new reason.");
        await _browser.TapAsync($"/items/{id}/suggestion", Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        await _browser.TapAsync($"/items/{id}/rating", Ct, ("verdict", "Skip"), ("suggestionId", shown));

        var rating = (await Taste.GetRatingAsync(id, Ct))!;
        Assert.Equal(shown, rating.SuggestionId);
        Assert.Equal("What Winnow thought.", (await Taste.GetSuggestionByIdAsync(shown, Ct))!.Reason);
        Assert.Contains("The new reason.", await _browser.PageAsync($"/items/{id}", Ct));
    }

    [Fact]
    public async Task Reading_opening_and_deleting_never_make_a_rating()
    {
        var id = await SeedAsync();
        await _browser.PageAsync("/", Ct);
        await _browser.PageAsync($"/items/{id}", Ct);
        await _browser.TapAsync($"/items/{id}/watched", Ct, ("watched", "true"));
        Assert.Null(await Taste.GetRatingAsync(id, Ct));

        await _browser.PostFormAsync($"/items/{id}/delete", [], cancellationToken: Ct);

        Assert.Null(await Taste.GetRatingAsync(id, Ct));
    }

    [Fact]
    public async Task Everything_works_without_javascript_as_plain_forms()
    {
        var id = await SeedAsync("skip");
        var page = await _browser.GetStringAsync($"/items/{id}", Ct);
        var token = Regex.Match(page, "(?s)id=\"rating-[^\"]*\".*?name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);

        var rated = await _browser.PostFormAsync($"/items/{id}/rating", [new("verdict", "Watch")], WebUtility.HtmlDecode(token), Ct);
        var watched = await _browser.PostFormAsync($"/items/{id}/watched", [new("watched", "true")], cancellationToken: Ct);
        var removed = await _browser.PostFormAsync($"/items/{id}/rating/remove", [], cancellationToken: Ct);

        Assert.All([rated, watched, removed], r => Assert.EndsWith($"/{id}", r.Headers.Location!.OriginalString));
        foreach (var path in new[] { "rating", "rating/remove", "watched" })
        {
            Assert.EndsWith($"/{id}", (await _browser.GetAsync($"/items/{id}/{path}", Ct)).Headers.Location!.OriginalString);
        }
    }

    [Fact]
    public async Task What_is_no_rating_is_refused()
    {
        var id = await SeedAsync();
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var failed = (await _browser.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct)).ItemIdFromRedirect();
        await _app.WaitForItemAsync(failed, i => i.Status == ItemStatus.Failed, Ct);

        async Task<HttpStatusCode> Rate(string item, params (string, string)[] fields) => (await _browser.TapAsync($"/items/{item}/rating", Ct, fields)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id));
        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id, ("verdict", "Maybe")));
        Assert.Equal(HttpStatusCode.BadRequest, await Rate(id, ("verdict", "Skip"), ("words", new string('x', 501))));
        Assert.Equal(HttpStatusCode.Conflict, await Rate(failed, ("verdict", "Skip")));
        Assert.Equal(HttpStatusCode.NotFound, await Rate("01JD0000000000000000000000", ("verdict", "Skip")));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.TapAsync("/items/01JD0000000000000000000000/rating/remove", Ct)).StatusCode);
    }
}
