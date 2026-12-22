using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;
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

        var rest = await GetAsync($"/ratings?limit=2&cursor={page.GetProperty("nextCursor").GetString()}");
        var last = Assert.Single(rest.GetProperty("ratings").EnumerateArray());
        Assert.Equal((first, JsonValueKind.Null, "Title of aaaaaaaaaaa"), (last.GetProperty("id").GetString(), last.GetProperty("itemId").ValueKind, last.GetProperty("title").GetString()));
        Assert.Equal(JsonValueKind.Null, rest.GetProperty("nextCursor").ValueKind);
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

        Assert.Equal("skip", (await GetAsync($"/ratings/{id}")).GetProperty("verdict").GetString());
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
    public async Task All_ratings_can_be_forgotten_and_the_export_is_the_same_file_as_the_pages()
    {
        await RatedAsync("aaaaaaaaaaa");
        var export = await _client.GetAsync("/api/v1/taste/export", Ct);
        Assert.Equal(await _client.GetStringAsync("/taste/export", Ct), await export.Content.ReadAsStringAsync(Ct));
        Assert.Equal("application/json", export.Content.Headers.ContentType!.MediaType);
        Assert.Equal(1, (await JsonAsync(export)).GetProperty("ratings").GetArrayLength());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync("/api/v1/taste/ratings", Ct)).StatusCode);

        Assert.Equal(0, (await GetAsync("/ratings")).GetProperty("ratings").GetArrayLength());
    }
}
