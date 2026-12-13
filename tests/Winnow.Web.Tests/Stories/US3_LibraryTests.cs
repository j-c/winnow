using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories;

/// <summary>User story 3: the library, duplicates and delete (spec US3 scenarios S1–S5).</summary>
public sealed partial class US3_LibraryTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;
    private readonly ManualResetEventSlim _gate = new(false);
    private int _counter;

    public US3_LibraryTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _gate.Set();
        _browser.Dispose();
        _app.Dispose();
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CaptionContent Content(string title, string channel) => new(
        new VideoDetails(title, channel, "https://www.youtube.com/@chan", 754, "https://i.ytimg.com/vi/x/hq.jpg", new DateOnly(2026, 3, 4)),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist(string verdict = "watch") => new(
        "A summary.",
        [new KeyPointOutput("one", 0, null, false), new KeyPointOutput("two", 200, null, false), new KeyPointOutput("three", 400, null, verdict == "skim")],
        verdict,
        "reason",
        "audience");

    private async Task<string> ProcessAsync(string video, string title, string channel = "A Channel", string verdict = "watch", bool gated = false)
    {
        var content = Content(title, channel);
        _app.Captions.For(video, () =>
        {
            if (gated)
            {
                _gate.Wait(Wait);
            }

            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(Gist(verdict));
        var id = (await _browser.SubmitLinkAsync($"https://youtu.be/{video}", Ct)).ItemIdFromRedirect();
        if (!gated)
        {
            await WaitUntilAsync(id, ItemStatus.Done);
        }

        return id;
    }

    private async Task WaitUntilAsync(string id, ItemStatus status)
    {
        var items = _app.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            if ((await items.GetAsync(id, Ct))?.Status == status)
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        throw new TimeoutException($"Item {id} never became {status}.");
    }

    private async Task SeedDoneAsync(int count)
    {
        await _app.SeedDoneItemsAsync(count, _counter + 1, Ct);
        _counter += count;
    }

    private static List<string> RowTitles(string html) => [.. RowTitle().Matches(html).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value))];

    [GeneratedRegex("class=\"row-title\" href=\"/items/[0-9A-Za-z]+\">([^<]*)<")]
    private static partial Regex RowTitle();

    [Fact]
    public async Task US3_S1_The_library_lists_gists_newest_first_with_title_channel_thumbnail_duration_and_verdict()
    {
        await ProcessAsync("aaaaaaaaaaa", "First video", "Channel One", "watch");
        await ProcessAsync("bbbbbbbbbbb", "Second video", "Channel Two", "skip");

        var html = await _browser.GetStringAsync("/", Ct);

        Assert.Equal(["Second video", "First video"], RowTitles(html));
        Assert.Contains("Channel One", html);
        Assert.Contains("Channel Two", html);
        Assert.Contains("12:34", html); // 754 s
        Assert.Contains("src=\"https://i.ytimg.com/vi/x/hq.jpg\"", html);
        Assert.Contains("Worth watching", html);
        Assert.Contains("Safe to skip", html);
        Assert.DoesNotContain("id=\"empty\"", html);
    }

    [Fact]
    public async Task US3_S1_An_empty_library_invites_the_first_link()
    {
        var html = await _browser.GetStringAsync("/", Ct);

        Assert.Contains("id=\"empty\"", html);
        Assert.Contains("Paste a YouTube link", html);
        Assert.Empty(RowTitles(html));
    }

    [Fact]
    public async Task US3_S1_Failed_items_are_in_the_library_with_their_reason()
    {
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var id = (await _browser.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct)).ItemIdFromRedirect();
        await WaitUntilAsync(id, ItemStatus.Failed);

        var html = await _browser.GetStringAsync("/", Ct);

        Assert.Contains("no captions in its own language", html);
        Assert.Contains($"href=\"/items/{id}\"", html);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=aaaaaaaaaaa&t=30s")]
    [InlineData("https://youtu.be/aaaaaaaaaaa?si=xyz")]
    [InlineData("https://m.youtube.com/shorts/aaaaaaaaaaa")]
    public async Task US3_S2_Resubmitting_a_finished_video_in_any_form_shows_the_existing_gist_and_starts_nothing(string link)
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "First video");
        var calls = _app.Llm.Requests.Count;
        var fetches = _app.Captions.Fetched.Count;

        var response = await _browser.SubmitLinkAsync(link, Ct);

        Assert.Equal(id, response.ItemIdFromRedirect());
        await Task.Delay(300, Ct);
        Assert.Equal(calls, _app.Llm.Requests.Count);
        Assert.Equal(fetches, _app.Captions.Fetched.Count);
        Assert.Single(await _app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 10, Ct));
    }

    [Fact]
    public async Task US3_S2_An_htmx_resubmit_is_sent_to_the_existing_item_page()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "First video");
        var token = await _browser.GetTokenAsync("/", Ct);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/items") { Content = new FormUrlEncodedContent([new("Link", "https://youtu.be/aaaaaaaaaaa"), new("__RequestVerificationToken", token)]) };
        request.Headers.Add("HX-Request", "true");

        var response = await _browser.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"/Items/{id}", response.Headers.GetValues("HX-Redirect").Single(), ignoreCase: true);
    }

    [Fact]
    public async Task US3_S3_A_video_still_in_progress_shows_the_existing_item_rather_than_a_duplicate()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Slow video", gated: true);
        await WaitUntilAsync(id, ItemStatus.FetchingCaptions);

        var again = await _browser.SubmitLinkAsync("https://www.youtube.com/watch?v=aaaaaaaaaaa", Ct);

        Assert.Equal(id, again.ItemIdFromRedirect());
        Assert.Single(await _app.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 10, Ct));
        Assert.Single(_app.Captions.Fetched);
    }

    [Fact]
    public async Task US3_S4_Delete_asks_for_confirmation_then_removes_the_gist_and_the_video_can_be_submitted_again()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Doomed video");
        var confirm = await _browser.GetStringAsync($"/items/{id}/delete", Ct);
        Assert.Contains("Delete this gist?", confirm);
        Assert.Contains("Doomed video", confirm);
        Assert.NotNull(await _app.Services.GetRequiredService<IItemRepository>().GetAsync(id, Ct)); // asking changed nothing

        var token = await _browser.GetTokenAsync($"/items/{id}/delete", Ct);
        var response = await _browser.PostFormAsync($"/items/{id}/delete", [], token, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
        Assert.Empty(RowTitles(await _browser.GetStringAsync("/", Ct)));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync($"/items/{id}", Ct)).StatusCode);
        var repository = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Null(await repository.GetGistAsync(id, Ct));
        Assert.Null(await repository.GetTranscriptAsync(id, Ct));

        _app.Llm.Returns(Gist());
        var fetchesBefore = _app.Captions.Fetched.Count;
        var again = (await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();
        await WaitUntilAsync(again, ItemStatus.Done);
        Assert.NotEqual(id, again);
        Assert.Equal(fetchesBefore + 1, _app.Captions.Fetched.Count);
    }

    [Fact]
    public async Task US3_S4_Delete_needs_the_antiforgery_token_and_unknown_items_are_404()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Safe video");

        var withoutToken = await _browser.PostAsync($"/items/{id}/delete", new FormUrlEncodedContent([]), Ct);
        var token = await _browser.GetTokenAsync("/", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.NotNull(await _app.Services.GetRequiredService<IItemRepository>().GetAsync(id, Ct));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.GetAsync("/items/nope/delete", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.PostFormAsync("/items/nope/delete", [], token, Ct)).StatusCode);
    }

    [Fact]
    public async Task US3_S4_Deleting_an_item_in_progress_stops_it_and_nothing_comes_back()
    {
        var id = await ProcessAsync("aaaaaaaaaaa", "Slow video", gated: true);
        await WaitUntilAsync(id, ItemStatus.FetchingCaptions);
        var token = await _browser.GetTokenAsync($"/items/{id}/delete", Ct);

        await _browser.PostFormAsync($"/items/{id}/delete", [], token, Ct);
        _gate.Set();
        await Task.Delay(500, Ct);

        var repository = _app.Services.GetRequiredService<IItemRepository>();
        Assert.Null(await repository.GetAsync(id, Ct));
        Assert.Null(await repository.GetGistAsync(id, Ct));
        Assert.Empty(RowTitles(await _browser.GetStringAsync("/", Ct)));
    }

    [Fact]
    public async Task US3_S5_Older_gists_load_a_page_at_a_time_as_the_page_scrolls()
    {
        await SeedDoneAsync(45);

        var first = await _browser.GetStringAsync("/", Ct);
        var firstTitles = RowTitles(first);
        var next = Regex.Match(first, "hx-get=\"(/items\\?cursor=[^\"]+)\"").Groups[1].Value;
        var second = await _browser.GetStringAsync(System.Net.WebUtility.HtmlDecode(next), Ct);
        var secondTitles = RowTitles(second);
        var nextOfSecond = Regex.Match(second, "hx-get=\"(/items\\?cursor=[^\"]+)\"").Groups[1].Value;
        var third = await _browser.GetStringAsync(System.Net.WebUtility.HtmlDecode(nextOfSecond), Ct);
        var thirdTitles = RowTitles(third);

        Assert.Equal(20, firstTitles.Count);
        Assert.Equal(20, secondTitles.Count);
        Assert.Equal(5, thirdTitles.Count);
        Assert.Contains("hx-trigger=\"revealed\"", first);
        Assert.DoesNotContain("hx-trigger=\"revealed\"", third);
        var all = firstTitles.Concat(secondTitles).Concat(thirdTitles).ToList();
        Assert.Equal(45, all.Distinct().Count());
        Assert.Equal(all.OrderByDescending(t => t, StringComparer.Ordinal), all); // newest first: seeded in increasing order
    }

    [Fact]
    public async Task US3_S5_A_new_item_arriving_while_scrolling_does_not_shift_or_repeat_pages()
    {
        await SeedDoneAsync(25);
        var first = await _browser.GetStringAsync("/", Ct);
        var next = System.Net.WebUtility.HtmlDecode(Regex.Match(first, "hx-get=\"(/items\\?cursor=[^\"]+)\"").Groups[1].Value);

        await SeedDoneAsync(3);
        var second = await _browser.GetStringAsync(next, Ct);

        Assert.Equal(5, RowTitles(second).Count);
        Assert.Empty(RowTitles(second).Intersect(RowTitles(first)));
    }

    [Theory]
    [InlineData("/items?cursor=not-a-cursor")]
    [InlineData("/items?cursor=")]
    public async Task US3_S5_A_bad_cursor_is_rejected(string url)
    {
        var response = await _browser.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task US3_Items_without_a_cursor_goes_home()
    {
        var response = await _browser.GetAsync("/items", Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }
}
