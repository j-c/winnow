using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Api;

/// <summary>The JSON API (contracts/openapi.yaml): status codes, shapes, enumeration casing and stable problem codes (FR-024, FR-025).</summary>
public sealed class ItemsApiTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _client;

    public ItemsApiTests() => _client = _app.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CaptionContent Content(TranscriptKind kind = TranscriptKind.Human) => new(
        new VideoDetails("A clip", "A channel", "https://www.youtube.com/@chan", 600, "https://i.ytimg.com/x.jpg", new DateOnly(2026, 3, 4)),
        "en",
        kind,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist() => new(
        "A summary.",
        [new KeyPointOutput("one", 0, "this is spoken sentence number 0 about the topic at hand"), new KeyPointOutput("two", 200, null), new KeyPointOutput("three", 400, null)],
        "audience",
        []);

    private async Task<JsonElement> PostSubmitAsync(string url, HttpStatusCode expected)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/items", new { url }, Ct);
        Assert.Equal(expected, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();
    }

    private async Task<string> SubmitDoneAsync(string video, TranscriptKind kind = TranscriptKind.Human, string verdict = "skim")
    {
        var content = Content(kind);
        _app.Captions.For(video, CaptionResult.Success(content));
        _app.Llm.Returns(Gist()).ReturnsVerdict(verdict, "reason", jumpTo: verdict == "skim" ? ["K2"] : []);
        var result = await PostSubmitAsync($"https://youtu.be/{video}", HttpStatusCode.Accepted);
        var id = result.GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Done);
        return id;
    }

    private async Task WaitAsync(string id, ItemStatus status)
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

    private static string Code(JsonElement problem) => problem.GetProperty("code").GetString()!;

    [Fact]
    public async Task Submitting_a_url_returns_202_with_a_location_and_the_queued_item()
    {
        _app.Captions.For("aaaaaaaaaaa", () => throw new OperationCanceledException()); // never completes: the item stays in progress
        var response = await _client.PostAsJsonAsync("/api/v1/items", new { url = "https://youtu.be/aaaaaaaaaaa?t=3" }, Ct);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var id = body.GetProperty("item").GetProperty("id").GetString()!;
        Assert.Equal($"/api/v1/items/{id}", response.Headers.Location!.OriginalString);
        Assert.False(body.GetProperty("duplicate").GetBoolean());
        Assert.Equal("queued", body.GetProperty("item").GetProperty("status").GetString());
        var video = body.GetProperty("item").GetProperty("video");
        Assert.Equal("aaaaaaaaaaa", video.GetProperty("videoId").GetString());
        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa", video.GetProperty("url").GetString());
        Assert.Equal(JsonValueKind.Null, video.GetProperty("title").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("item").GetProperty("failure").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("item").GetProperty("verdict").ValueKind);
    }

    [Fact]
    public async Task US4_S1_Resubmitting_returns_200_with_duplicate_true_and_starts_nothing()
    {
        var id = await SubmitDoneAsync("aaaaaaaaaaa");
        var calls = _app.Llm.Requests.Count;

        var again = await PostSubmitAsync("https://www.youtube.com/watch?v=aaaaaaaaaaa&t=9s", HttpStatusCode.OK);

        Assert.True(again.GetProperty("duplicate").GetBoolean());
        Assert.Equal(id, again.GetProperty("item").GetProperty("id").GetString());
        Assert.Equal("done", again.GetProperty("item").GetProperty("status").GetString());
        Assert.Equal("skim", again.GetProperty("item").GetProperty("verdict").GetString());
        Assert.Equal(calls, _app.Llm.Requests.Count);
    }

    [Theory]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("hello")]
    public async Task A_url_that_is_not_a_video_is_400_invalid_url(string url)
    {
        var problem = await PostSubmitAsync(url, HttpStatusCode.BadRequest);

        Assert.Equal("invalid_url", Code(problem));
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("title").GetString()));
        Assert.StartsWith("urn:winnow:problem:", problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_url_longer_than_the_limit_is_400_invalid_url()
    {
        var problem = await PostSubmitAsync("https://youtu.be/dQw4w9WgXcQ?" + new string('a', 3000), HttpStatusCode.BadRequest);

        Assert.Equal("invalid_url", Code(problem));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"url\": \"  \"}")]
    [InlineData("{\"url\": 5}")]
    [InlineData("not json")]
    [InlineData("")]
    public async Task A_malformed_body_is_400_invalid_request(string body)
    {
        var response = await _client.PostAsync("/api/v1/items", new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);
        var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", Code(problem));
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task A_body_that_is_not_json_is_400_invalid_request()
    {
        var response = await _client.PostAsync("/api/v1/items", new StringContent("url=x", System.Text.Encoding.UTF8, "application/x-www-form-urlencoded"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", Code(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement));
    }

    [Fact]
    public async Task US4_S2_A_finished_item_carries_the_gist_with_snake_case_enumerations()
    {
        var id = await SubmitDoneAsync("aaaaaaaaaaa", TranscriptKind.AutoGenerated);

        var item = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);

        Assert.Equal("done", item.GetProperty("status").GetString());
        Assert.Equal("skim", item.GetProperty("verdict").GetString());
        Assert.Equal("A clip", item.GetProperty("video").GetProperty("title").GetString());
        Assert.Equal("2026-03-04", item.GetProperty("video").GetProperty("publishedAt").GetString());
        Assert.Equal(JsonValueKind.String, item.GetProperty("completedAt").ValueKind);
        var gist = item.GetProperty("gist");
        Assert.Equal("A summary.", gist.GetProperty("tldr").GetString());
        Assert.Equal("skim", gist.GetProperty("suggestion").GetProperty("verdict").GetString());
        Assert.Equal("full", gist.GetProperty("completeness").GetString());
        Assert.Equal(0, gist.GetProperty("uncoveredRanges").GetArrayLength());
        Assert.Equal("auto_generated", gist.GetProperty("captions").GetProperty("kind").GetString());
        Assert.Equal("en", gist.GetProperty("captions").GetProperty("language").GetString());
        Assert.False(string.IsNullOrEmpty(gist.GetProperty("provider").GetString()));
        var points = gist.GetProperty("keyPoints");
        Assert.Equal(3, points.GetArrayLength());
        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa&t=200s", points[1].GetProperty("videoUrl").GetString());
        Assert.True(points[1].GetProperty("worthJumpingTo").GetBoolean());
        Assert.Equal(JsonValueKind.Null, points[1].GetProperty("quote").ValueKind);
        Assert.Equal("this is spoken sentence number 0 about the topic at hand", points[0].GetProperty("quote").GetString());
    }

    [Fact]
    public async Task A_finished_item_has_its_suggestion_and_says_when_there_is_none()
    {
        var close = await _app.SeedGistAsync("ccccccccccc", additions: [], verdict: "skip", reason: "Nothing new.", closeCall: true, cancellationToken: Ct);
        var without = await _app.SeedGistAsync("ddddddddddd", additions: [], verdict: null, cancellationToken: Ct);

        var item = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{close}", Ct);
        var suggestion = item.GetProperty("gist").GetProperty("suggestion");
        Assert.True(item.GetProperty("closeCall").GetBoolean());
        Assert.Equal(("skip", "Nothing new.", "seed", "seed-model"), (
            suggestion.GetProperty("verdict").GetString(), suggestion.GetProperty("reason").GetString(), suggestion.GetProperty("provider").GetString(), suggestion.GetProperty("model").GetString()));
        Assert.True(suggestion.GetProperty("closeCall").GetBoolean() && suggestion.GetProperty("withAdditions").GetBoolean());
        Assert.Equal(26, suggestion.GetProperty("id").GetString()!.Length);
        Assert.Equal("ready", item.GetProperty("gist").GetProperty("suggestionState").GetString());

        var bare = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{without}", Ct);
        Assert.Equal("done", bare.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, bare.GetProperty("verdict").ValueKind);
        Assert.False(bare.GetProperty("closeCall").GetBoolean());
        Assert.Equal(JsonValueKind.Null, bare.GetProperty("gist").GetProperty("suggestion").ValueKind);
        Assert.Equal("failed", bare.GetProperty("gist").GetProperty("suggestionState").GetString());
    }

    [Fact]
    public async Task What_watching_adds_is_listed_empty_or_null_and_carries_the_marks_of_the_suggestion()
    {
        var with = await _app.SeedGistAsync("ccccccccccc", additions: [new(20, "greeting", AdditionKind.Filler), new(300, "an example", AdditionKind.Substance)], verdict: "skim", marks: ["A2"], cancellationToken: Ct);
        var nothing = await _app.SeedGistAsync("ddddddddddd", additions: [], cancellationToken: Ct);
        var older = await _app.SeedGistAsync("eeeeeeeeeee", additions: null, cancellationToken: Ct);
        async Task<JsonElement> AdditionsAsync(string id) => (await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct)).GetProperty("gist").GetProperty("additions");

        var parts = await AdditionsAsync(with);

        Assert.Equal(("greeting", "filler", false), (parts[0].GetProperty("what").GetString(), parts[0].GetProperty("kind").GetString(), parts[0].GetProperty("worthJumpingTo").GetBoolean()));
        Assert.Equal(("an example", "substance", true), (parts[1].GetProperty("what").GetString(), parts[1].GetProperty("kind").GetString(), parts[1].GetProperty("worthJumpingTo").GetBoolean()));
        Assert.Equal((300, "https://www.youtube.com/watch?v=ccccccccccc&t=300s"), (parts[1].GetProperty("startSeconds").GetInt32(), parts[1].GetProperty("videoUrl").GetString()));
        Assert.Equal(0, (await AdditionsAsync(nothing)).GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await AdditionsAsync(older)).ValueKind);
    }

    [Fact]
    public async Task A_suggestion_can_be_made_again_through_the_api()
    {
        var id = await _app.SeedGistAsync("ccccccccccc", additions: [], cancellationToken: Ct);
        using var making = new ManualResetEventSlim(false);
        _app.Llm.ReturnsVerdictAfter(making, "skip", "The new reason.");

        var response = await _client.PostAsync($"/api/v1/items/{id}/suggestion", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal($"/api/v1/items/{id}", response.Headers.Location!.OriginalString);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal("pending", body.GetProperty("gist").GetProperty("suggestionState").GetString());
        making.Set();
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
        Assert.Equal("skip", (await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct)).GetProperty("verdict").GetString());
    }

    [Fact]
    public async Task A_suggestion_for_an_unfinished_or_unknown_item_is_refused()
    {
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var id = (await PostSubmitAsync("https://youtu.be/fffffffffff", HttpStatusCode.Accepted)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Failed);

        var unfinished = await _client.PostAsync($"/api/v1/items/{id}/suggestion", null, Ct);
        var unknown = await _client.PostAsync("/api/v1/items/01JD0000000000000000000000/suggestion", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, unfinished.StatusCode);
        Assert.Equal("not_finished", Code(JsonDocument.Parse(await unfinished.Content.ReadAsStringAsync(Ct)).RootElement));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task A_gist_can_be_made_again_through_the_api_and_the_old_one_is_there_until_then()
    {
        var id = await _app.SeedGistAsync("ccccccccccc", additions: [], tags: ["old tag"], cancellationToken: Ct);
        Assert.Equal(("none", JsonValueKind.Null), Reprocess(await GetAsync(id)));
        using var making = new ManualResetEventSlim(false);
        _app.Llm.Returns(Gist()).ReturnsTagsAfter(making, "new tag");

        var response = await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal($"/api/v1/items/{id}", response.Headers.Location!.OriginalString);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(("pending", JsonValueKind.Null), Reprocess(body));
        Assert.Equal("done", body.GetProperty("status").GetString());
        Assert.Equal("TL;DR of A seeded talk.", body.GetProperty("gist").GetProperty("tldr").GetString());

        // The same answer again, and to "Suggest again", which starts nothing meanwhile.
        foreach (var path in new[] { "reprocess", "suggestion" })
        {
            var again = await _client.PostAsync($"/api/v1/items/{id}/{path}", null, Ct);
            Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
            var gist = JsonDocument.Parse(await again.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("gist");
            Assert.Equal(("pending", "ready"), (gist.GetProperty("reprocessState").GetString(), gist.GetProperty("suggestionState").GetString()));
        }

        making.Set();
        await _app.WaitForItemAsync(id, i => i.ReprocessState == ReprocessState.None, Ct);
        var after = await GetAsync(id);
        Assert.Equal(("none", JsonValueKind.Null), Reprocess(after));
        Assert.Equal(("A summary.", "new tag"), (after.GetProperty("gist").GetProperty("tldr").GetString(), after.GetProperty("gist").GetProperty("tags")[0].GetString()));
        Assert.Equal(["gist", "verdict", "tags"], _app.Llm.Requests.Select(r => r.Task));
    }

    [Fact]
    public async Task A_gist_that_could_not_be_made_again_says_why_in_plain_words()
    {
        var id = await _app.SeedGistAsync("ccccccccccc", additions: [], cancellationToken: Ct);
        _app.Llm.Fails(LlmErrorKind.Unavailable).Fails(LlmErrorKind.Unavailable).Fails(LlmErrorKind.Unavailable);

        await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);
        await _app.WaitForFailedReprocessingAsync(id, Ct);

        var item = await GetAsync(id);
        Assert.Equal(("done", JsonValueKind.Null), (item.GetProperty("status").GetString(), item.GetProperty("failure").ValueKind));
        Assert.Equal(("failed", JsonValueKind.Object), Reprocess(item));
        var failure = item.GetProperty("gist").GetProperty("reprocessFailure");
        Assert.Equal(("provider_unavailable", true), (failure.GetProperty("code").GetString(), failure.GetProperty("retryable").GetBoolean()));
        Assert.Equal(FailureMessages.For(FailureCode.ProviderUnavailable), failure.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Making_an_unfinished_or_unknown_gist_again_is_refused()
    {
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var id = (await PostSubmitAsync("https://youtu.be/fffffffffff", HttpStatusCode.Accepted)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Failed);

        var unfinished = await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);
        var unknown = await _client.PostAsync("/api/v1/items/01JD0000000000000000000000/reprocess", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, unfinished.StatusCode);
        Assert.Equal("not_finished", Code(JsonDocument.Parse(await unfinished.Content.ReadAsStringAsync(Ct)).RootElement));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    /// <summary>Runs something once, between two reads of the loader.</summary>
    public class Interrupting : System.Reflection.DispatchProxy
    {
        public ITasteRepository Inner { get; set; } = null!;

        public Func<Task>? Between { get; set; }

        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            if (method!.Name == nameof(ITasteRepository.GetSuggestionAsync) && Between is { } once)
            {
                Between = null;
                Task.Run(once).Wait();
            }

            return method.Invoke(Inner, args);
        }
    }

    [Fact]
    public async Task A_gist_that_is_replaced_while_it_is_read_is_the_old_one_or_the_new_one_and_never_parts_of_both()
    {
        var id = await _app.SeedGistAsync("ccccccccccc", additions: [], reason: "The old reason.", tags: ["old tag"], cancellationToken: Ct);
        var (items, taste) = (_app.Services.GetRequiredService<IItemRepository>(), System.Reflection.DispatchProxy.Create<ITasteRepository, Interrupting>());
        var interrupting = (Interrupting)(object)taste;
        interrupting.Inner = _app.Services.GetRequiredService<ITasteRepository>();
        interrupting.Between = async () =>
        {
            _app.Time.Advance(TimeSpan.FromSeconds(1));
            _app.Llm.Returns(Gist()).ReturnsVerdict("skip", "The new reason.").ReturnsTags("new tag");
            await _client.PostAsync($"/api/v1/items/{id}/reprocess", null, Ct);
            await _app.WaitForItemAsync(id, i => i.ReprocessState == ReprocessState.None, Ct);
        };

        var view = (await new Winnow.Web.Api.ItemViewLoader(items, taste, _app.Services.GetRequiredService<TasteDescriptionService>()).LoadAsync(id, Ct))!;

        Assert.Equal(("A summary.", "new tag", "The new reason."), (view.Gist!.Tldr, view.Gist.Tags[0].Name, view.Suggestion!.Reason));
    }

    private async Task<JsonElement> GetAsync(string id) => await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);

    private static (string?, JsonValueKind) Reprocess(JsonElement item) =>
        (item.GetProperty("gist").GetProperty("reprocessState").GetString(), item.GetProperty("gist").GetProperty("reprocessFailure").ValueKind);

    [Fact]
    public async Task An_item_that_is_not_done_has_no_gist_and_a_failed_one_has_its_failure()
    {
        _app.Captions.For("bbbbbbbbbbb", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var result = await PostSubmitAsync("https://youtu.be/bbbbbbbbbbb", HttpStatusCode.Accepted);
        var id = result.GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Failed);

        var item = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);

        Assert.Equal("failed", item.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("gist").ValueKind);
        var failure = item.GetProperty("failure");
        Assert.Equal("no_captions", failure.GetProperty("code").GetString());
        Assert.Equal("This video has no captions in its own language.", failure.GetProperty("message").GetString());
        Assert.False(failure.GetProperty("retryable").GetBoolean());
    }

    [Fact]
    public async Task The_status_names_follow_the_contract_while_an_item_is_in_progress()
    {
        using var gate = new ManualResetEventSlim(false);
        var content = Content();
        _app.Captions.For("ccccccccccc", () =>
        {
            gate.Wait(Wait);
            return CaptionResult.Success(content);
        });
        _app.Llm.Returns(Gist());
        var id = (await PostSubmitAsync("https://youtu.be/ccccccccccc", HttpStatusCode.Accepted)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.FetchingCaptions);

        var item = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);

        Assert.Equal("fetching_captions", item.GetProperty("status").GetString());
        gate.Set();
        await WaitAsync(id, ItemStatus.Done);
    }

    [Fact]
    public async Task A_suggestion_names_the_gists_of_its_ratings_and_a_rating_the_tldr_of_its_gist()
    {
        var kept = await _app.SeedGistAsync("aaaaaaaaaaa", "First", additions: [], cancellationToken: Ct);
        var deleted = await _app.SeedGistAsync("bbbbbbbbbbb", "Second", additions: [], cancellationToken: Ct);
        foreach (var rated in new[] { kept, deleted })
        {
            var rating = await _client.PutAsJsonAsync($"/api/v1/items/{rated}/rating", new { verdict = "skip" }, Ct);
            Assert.StartsWith("TL;DR of ", JsonDocument.Parse(await rating.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("tldr").GetString());
        }

        var id = await _app.SeedGistAsync("ccccccccccc", additions: [], cancellationToken: Ct);
        await _client.PostAsync($"/api/v1/items/{id}/suggestion", null, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
        await _client.DeleteAsync($"/api/v1/items/{deleted}", Ct);

        var considered = (await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct)).GetProperty("gist").GetProperty("suggestion").GetProperty("ratingsConsidered");

        Assert.Equal(
            [("First", kept), ("Second", null)],
            considered.EnumerateArray().Select(r => (r.GetProperty("title").GetString()!, r.GetProperty("itemId").GetString())).OrderBy(r => r.Item1, StringComparer.Ordinal));
        var own = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{kept}", Ct);
        Assert.Equal("TL;DR of First.", own.GetProperty("gist").GetProperty("rating").GetProperty("tldr").GetString());
    }

    [Fact]
    public async Task An_unknown_item_is_404_not_found_on_every_route()
    {
        foreach (var (method, path) in new[] { ("GET", "/api/v1/items/nope"), ("GET", "/api/v1/items/nope/transcript"), ("DELETE", "/api/v1/items/nope"), ("POST", "/api/v1/items/nope/retry") })
        {
            var response = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("not_found", Code(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement));
        }
    }

    [Fact]
    public async Task The_library_is_listed_newest_first_a_page_at_a_time()
    {
        await _app.SeedDoneItemsAsync(7, cancellationToken: Ct);

        var first = await _client.GetFromJsonAsync<JsonElement>("/api/v1/items?limit=3", Ct);
        var cursor = first.GetProperty("nextCursor").GetString()!;
        var second = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items?limit=3&cursor={Uri.EscapeDataString(cursor)}", Ct);
        var third = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items?limit=3&cursor={Uri.EscapeDataString(second.GetProperty("nextCursor").GetString()!)}", Ct);

        string[] Titles(JsonElement page) => [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("video").GetProperty("title").GetString()!)];
        Assert.Equal(["Seeded video 0000007", "Seeded video 0000006", "Seeded video 0000005"], Titles(first));
        Assert.Equal(["Seeded video 0000004", "Seeded video 0000003", "Seeded video 0000002"], Titles(second));
        Assert.Equal(["Seeded video 0000001"], Titles(third));
        Assert.Equal(JsonValueKind.Null, third.GetProperty("nextCursor").ValueKind);
    }

    [Fact]
    public async Task The_list_defaults_to_twenty_and_includes_the_verdict_of_finished_items()
    {
        await SubmitDoneAsync("aaaaaaaaaaa", verdict: "watch");
        await _app.SeedDoneItemsAsync(21, cancellationToken: Ct);

        var page = await _client.GetFromJsonAsync<JsonElement>("/api/v1/items", Ct);

        Assert.Equal(20, page.GetProperty("items").GetArrayLength());
        Assert.NotEqual(JsonValueKind.Null, page.GetProperty("nextCursor").ValueKind);
        var all = await _client.GetFromJsonAsync<JsonElement>("/api/v1/items?limit=100", Ct);
        Assert.Contains(all.GetProperty("items").EnumerateArray(), i => i.GetProperty("verdict").GetString() == "watch");
    }

    [Theory]
    [InlineData("/api/v1/items?cursor=garbage")]
    [InlineData("/api/v1/items?limit=0")]
    [InlineData("/api/v1/items?limit=101")]
    public async Task A_bad_cursor_or_limit_is_400_invalid_request(string url)
    {
        var response = await _client.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", Code(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement));
    }

    [Fact]
    public async Task The_transcript_can_be_fetched_once_it_exists()
    {
        var id = await SubmitDoneAsync("aaaaaaaaaaa");

        var transcript = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}/transcript", Ct);

        Assert.Equal("en", transcript.GetProperty("language").GetString());
        Assert.Equal("human", transcript.GetProperty("kind").GetString());
        var segments = transcript.GetProperty("segments");
        Assert.Equal(60, segments.GetArrayLength());
        Assert.Equal(10, segments[1].GetProperty("startSeconds").GetDouble());
        Assert.Equal(10, segments[1].GetProperty("durationSeconds").GetDouble());
        Assert.Contains("sentence number 1 ", segments[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task An_item_without_a_transcript_yet_is_404_for_it()
    {
        _app.Captions.For("ddddddddddd", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var id = (await PostSubmitAsync("https://youtu.be/ddddddddddd", HttpStatusCode.Accepted)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Failed);

        var response = await _client.GetAsync($"/api/v1/items/{id}/transcript", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Retry_re_queues_a_failed_item_with_202_and_refuses_one_that_has_not_failed_with_409()
    {
        var healthy = false;
        var content = Content();
        _app.Captions.For("eeeeeeeeeee", () => healthy ? CaptionResult.Success(content) : CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        _app.Llm.Returns(Gist());
        var id = (await PostSubmitAsync("https://youtu.be/eeeeeeeeeee", HttpStatusCode.Accepted)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitAsync(id, ItemStatus.Failed);
        healthy = true;

        var retried = await _client.PostAsync($"/api/v1/items/{id}/retry", null, Ct);
        var body = JsonDocument.Parse(await retried.Content.ReadAsStringAsync(Ct)).RootElement;
        await WaitAsync(id, ItemStatus.Done);
        var conflict = await _client.PostAsync($"/api/v1/items/{id}/retry", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(id, body.GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("not_retryable", Code(JsonDocument.Parse(await conflict.Content.ReadAsStringAsync(Ct)).RootElement));
    }

    [Fact]
    public async Task US4_S3_Deleting_returns_204_and_the_item_is_gone_and_can_be_submitted_again()
    {
        var id = await SubmitDoneAsync("aaaaaaaaaaa");

        var deleted = await _client.DeleteAsync($"/api/v1/items/{id}", Ct);
        var gone = await _client.GetAsync($"/api/v1/items/{id}", Ct);
        var second = await _client.DeleteAsync($"/api/v1/items/{id}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        _app.Llm.Returns(Gist());
        var again = await PostSubmitAsync("https://youtu.be/aaaaaaaaaaa", HttpStatusCode.Accepted);
        Assert.NotEqual(id, again.GetProperty("item").GetProperty("id").GetString());
    }

    [Fact]
    public async Task A_gist_has_its_tags_and_nothing_else_has_any()
    {
        _app.Llm.ReturnsTags("Rye Bread", "baking");
        var tagged = await SubmitDoneAsync("aaaaaaaaaaa");
        var plain = await SubmitDoneAsync("bbbbbbbbbbb");

        using var detail = JsonDocument.Parse(await _client.GetStringAsync($"/api/v1/items/{tagged}", Ct));
        Assert.Equal(["rye bread", "baking"], detail.RootElement.GetProperty("gist").GetProperty("tags").EnumerateArray().Select(t => t.GetString()));
        using var other = JsonDocument.Parse(await _client.GetStringAsync($"/api/v1/items/{plain}", Ct));
        Assert.Equal(0, other.RootElement.GetProperty("gist").GetProperty("tags").GetArrayLength());
        Assert.DoesNotContain("rye bread", await _client.GetStringAsync("/api/v1/items", Ct));
        Assert.DoesNotContain("tags", await _client.GetStringAsync("/api/v1/items", Ct));
    }
}
