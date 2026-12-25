using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Api;

/// <summary>The owner's taste through the API (specs/003-owner-taste/contracts/api.md).</summary>
public sealed class TasteApiTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _client;

    public TasteApiTests() => _client = _app.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private Task<JsonElement> GetAsync(string path) => _client.GetFromJsonAsync<JsonElement>("/api/v1/taste" + path, Ct);

    private Task<HttpResponseMessage> PutAsync(string path, string body) => _client.PutAsync("/api/v1/taste" + path, new StringContent(body, Encoding.UTF8, "application/json"), Ct);

    private async Task<(string ItemId, string RatingId)> RatedAsync(string video)
    {
        var id = await _app.SeedGistAsync(video, "Title of " + video, additions: [], cancellationToken: Ct);
        var rating = await JsonAsync(await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip", words = "Words" }, Ct));
        _app.Time.Advance(TimeSpan.FromSeconds(1));
        return (id, rating.GetProperty("id").GetString()!);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_description_is_read_saved_and_reset()
    {
        var before = await GetAsync("/description");
        Assert.Equal((TasteText.Default, true, TasteText.Default, false), (
            before.GetProperty("text").GetString(), before.GetProperty("isDefault").GetBoolean(), before.GetProperty("defaultText").GetString(), before.GetProperty("defaultChanged").GetBoolean()));

        var saved = await JsonAsync(await PutAsync("/description", """{"text":"Nur Beweise."}"""));
        Assert.Equal(("Nur Beweise.", false), (saved.GetProperty("text").GetString(), saved.GetProperty("isDefault").GetBoolean()));
        Assert.Equal(_app.Time.GetUtcNow(), saved.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal("Nur Beweise.", (await GetAsync("/description")).GetProperty("text").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/description", Ct)).StatusCode);
        Assert.True((await GetAsync("/description")).GetProperty("isDefault").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/description", Ct)).StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("""{"text":""}""")]
    [InlineData("""{"text":"  \n "}""")]
    [InlineData("""{"text":5}""")]
    public async Task What_is_no_description_is_400(string body) => await AssertProblemAsync(await PutAsync("/description", body), HttpStatusCode.BadRequest, "invalid_request");

    [Fact]
    public async Task A_description_over_the_limit_is_400()
    {
        await AssertProblemAsync(await PutAsync("/description", JsonSerializer.Serialize(new { text = new string('x', 4001) })), HttpStatusCode.BadRequest, "invalid_request");
    }

    [Fact]
    public async Task Ratings_are_listed_in_pages_newest_first_with_those_of_deleted_gists()
    {
        var (deleted, first) = await RatedAsync("aaaaaaaaaaa");
        var (there, second) = await RatedAsync("bbbbbbbbbbb");
        var (_, third) = await RatedAsync("ccccccccccc");
        await _client.DeleteAsync($"/api/v1/items/{deleted}", Ct);

        var page = await GetAsync("/ratings?limit=2");
        Assert.Equal([third, second], page.GetProperty("ratings").EnumerateArray().Select(r => r.GetProperty("id").GetString()));
        Assert.Equal(there, page.GetProperty("ratings")[1].GetProperty("itemId").GetString());
        Assert.Equal((3, "TL;DR of Title of ccccccccccc."), (page.GetProperty("total").GetInt32(), page.GetProperty("ratings")[0].GetProperty("tldr").GetString()));

        var rest = await GetAsync($"/ratings?limit=2&cursor={page.GetProperty("nextCursor").GetString()}");
        var last = Assert.Single(rest.GetProperty("ratings").EnumerateArray());
        Assert.Equal((first, JsonValueKind.Null, "Title of aaaaaaaaaaa"), (last.GetProperty("id").GetString(), last.GetProperty("itemId").ValueKind, last.GetProperty("title").GetString()));
        Assert.Equal(JsonValueKind.Null, rest.GetProperty("nextCursor").ValueKind);
        Assert.Equal((3, "TL;DR of Title of aaaaaaaaaaa."), (rest.GetProperty("total").GetInt32(), last.GetProperty("tldr").GetString()));
        Assert.Equal(3, (await GetAsync("/ratings")).GetProperty("ratings").GetArrayLength());
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("cursor=nonsense")]
    public async Task A_wrong_page_is_400(string query) => await AssertProblemAsync(await _client.GetAsync("/api/v1/taste/ratings?" + query, Ct), HttpStatusCode.BadRequest, "invalid_request");

    [Fact]
    public async Task The_rating_of_a_deleted_gist_is_read_corrected_and_forgotten_with_all_that_was_kept()
    {
        var (item, id) = await RatedAsync("aaaaaaaaaaa");
        await _client.DeleteAsync($"/api/v1/items/{item}", Ct);

        var rating = await GetAsync($"/ratings/{id}");
        Assert.Equal(("skip", "TL;DR of Title of aaaaaaaaaaa."), (rating.GetProperty("verdict").GetString(), rating.GetProperty("tldr").GetString()));
        var corrected = await JsonAsync(await PutAsync($"/ratings/{id}", """{"verdict":"watch","reasons":["needed_the_detail"],"watched":true}"""));
        Assert.Equal((id, "watch", true, JsonValueKind.Null), (
            corrected.GetProperty("id").GetString(), corrected.GetProperty("verdict").GetString(), corrected.GetProperty("watched").GetBoolean(), corrected.GetProperty("words").ValueKind));
        Assert.Equal("watch", corrected.GetProperty("suggested").GetProperty("verdict").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/v1/taste/ratings/{id}", Ct)).StatusCode);
        Assert.Null(await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(item, Ct));
        await AssertProblemAsync(await _client.GetAsync($"/api/v1/taste/ratings/{id}", Ct), HttpStatusCode.NotFound, "not_found");
        await AssertProblemAsync(await _client.DeleteAsync($"/api/v1/taste/ratings/{id}", Ct), HttpStatusCode.NotFound, "not_found");
        await AssertProblemAsync(await PutAsync($"/ratings/{id}", """{"verdict":"watch"}"""), HttpStatusCode.NotFound, "not_found");
    }

    [Fact]
    public async Task A_correction_that_is_no_rating_or_too_long_is_400()
    {
        var (_, id) = await RatedAsync("aaaaaaaaaaa");

        await AssertProblemAsync(await PutAsync($"/ratings/{id}", """{"verdict":"maybe"}"""), HttpStatusCode.BadRequest, "invalid_request");
        await AssertProblemAsync(await PutAsync($"/ratings/{id}", JsonSerializer.Serialize(new { verdict = "skip", words = new string('x', 1001) })), HttpStatusCode.BadRequest, "invalid_request");
        Assert.Equal("Words", (await GetAsync($"/ratings/{id}")).GetProperty("words").GetString());
    }

    [Fact]
    public async Task All_ratings_can_be_exported_as_one_file_and_forgotten()
    {
        await RatedAsync("aaaaaaaaaaa");
        var export = await _client.GetAsync("/api/v1/taste/export", Ct);
        Assert.Equal("application/json", export.Content.Headers.ContentType!.MediaType);
        Assert.Equal(1, (await JsonAsync(export)).GetProperty("ratings").GetArrayLength());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/ratings", Ct)).StatusCode);

        var none = await GetAsync("/ratings");
        Assert.Equal((0, 0), (none.GetProperty("ratings").GetArrayLength(), none.GetProperty("total").GetInt32()));
    }

    private async Task<JsonElement> UntilAsync(Func<JsonElement, bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (true)
        {
            var status = await GetAsync("/check");
            if (condition(status))
            {
                return status;
            }

            Assert.True(DateTime.UtcNow < deadline, "It took too long: " + status);
            await Task.Delay(20, Ct);
        }
    }

    private static bool IsNull(JsonElement status, string name) => status.GetProperty(name).ValueKind == JsonValueKind.Null;

    [Fact]
    public async Task The_plan_of_a_check_counts_every_part_of_long_captions()
    {
        await AssertProblemAsync(await _client.PostAsync("/api/v1/taste/check", null, Ct), HttpStatusCode.Conflict, "nothing_rated");
        await RatedAsync("aaaaaaaaaaa");
        var longOne = await _app.SeedGistAsync("bbbbbbbbbbb", additions: null, cancellationToken: Ct);
        var words = new string('w', 2000);
        await _app.Services.GetRequiredService<IItemRepository>().SaveTranscriptAsync(
            Transcript.Create(longOne, "en", TranscriptKind.Human, Enumerable.Range(0, 1000).Select(i => new TranscriptSegment(i, 1, words))), Ct);
        await _client.PutAsJsonAsync($"/api/v1/items/{longOne}/rating", new { verdict = "skip" }, Ct);

        var plan = (await GetAsync("/check")).GetProperty("plan");

        Assert.Equal((2, 1), (plan.GetProperty("gists").GetInt32(), plan.GetProperty("missingAdditions").GetInt32()));
        // Two million characters do not fit into one call. The parts are those that AdditionsWriter would read.
        var parts = _app.Services.GetRequiredService<AdditionsWriter>().CountCalls(
            (await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(longOne, Ct))!, (await _app.Services.GetRequiredService<IItemRepository>().GetTranscriptAsync(longOne, Ct))!);
        Assert.InRange(parts, 2, 100);
        Assert.Equal(4 + parts, plan.GetProperty("modelCalls").GetInt32());
        Assert.Empty(_app.Llm.Requests);
    }

    [Fact]
    public async Task A_check_is_started_followed_and_read()
    {
        using var gate = new ManualResetEventSlim(false);
        var (item, rating) = await RatedAsync("aaaaaaaaaaa");
        _app.Llm.Recorder = _app.Services.GetRequiredService<ILlmCallRecorder>();
        _app.Llm.ReturnsVerdictAfter(gate, "skip", "Slow.").ReturnsVerdict("watch");

        var started = await _client.PostAsync("/api/v1/taste/check", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var running = (await JsonAsync(started)).GetProperty("running");
        Assert.Equal((1, 0), (running.GetProperty("total").GetInt32(), running.GetProperty("done").GetInt32()));
        await AssertProblemAsync(await _client.PostAsync("/api/v1/taste/check", null, Ct), HttpStatusCode.Conflict, "check_running");
        gate.Set();

        var status = await UntilAsync(s => !IsNull(s, "latest"));
        Assert.True(IsNull(status, "running") && IsNull(status, "unfinished"));
        var latest = status.GetProperty("latest");
        Assert.Equal((200, 100, true, 0, false), (
            latest.GetProperty("inputTokens").GetInt32(), latest.GetProperty("outputTokens").GetInt32(), latest.GetProperty("tooFew").GetBoolean(),
            latest.GetProperty("failed").GetInt32(), latest.GetProperty("tasteChangedSince").GetBoolean()));
        Assert.Equal((1, 1), (latest.GetProperty("default").GetProperty("agreed").GetInt32(), latest.GetProperty("default").GetProperty("of").GetInt32()));
        Assert.Equal(0, latest.GetProperty("current").GetProperty("agreed").GetInt32());
        Assert.Equal(1, latest.GetProperty("current").GetProperty("byVerdict").GetProperty("skip").GetProperty("of").GetInt32());
        var difference = Assert.Single(latest.GetProperty("differences").EnumerateArray());
        Assert.Equal((rating, item, "skip", "watch"), (
            difference.GetProperty("ratingId").GetString(), difference.GetProperty("itemId").GetString(), difference.GetProperty("ownersVerdict").GetString(), difference.GetProperty("verdict").GetString()));
    }

    [Fact]
    public async Task A_check_can_be_stopped_and_says_so()
    {
        using var gate = new ManualResetEventSlim(false);
        await RatedAsync("aaaaaaaaaaa");
        _app.Llm.ReturnsVerdictAfter(gate, "skip", "Slow.");
        await _client.PostAsync("/api/v1/taste/check", null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/check", Ct)).StatusCode);

        var status = await GetAsync("/check");
        Assert.True(IsNull(status, "running") && IsNull(status, "latest"));
        Assert.Equal(("stopped", 0, 1), (
            status.GetProperty("unfinished").GetProperty("state").GetString(), status.GetProperty("unfinished").GetProperty("done").GetInt32(), status.GetProperty("unfinished").GetProperty("total").GetInt32()));
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/check", Ct)).StatusCode);
    }
}
