using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Api;

/// <summary>Rating through the API (specs/003-owner-taste/contracts/api.md).</summary>
public sealed class RatingApiTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _client;

    public RatingApiTests() => _client = _app.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SeedAsync(string video = "aaaaaaaaaaa") => _app.SeedGistAsync(video, "A talk", "A channel", additions: [], verdict: "skip", reason: "Nothing new.", cancellationToken: Ct);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;

    private Task<JsonElement> ItemAsync(string id) => _client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);

    [Fact]
    public async Task A_rating_is_put_read_replaced_and_removed()
    {
        var id = await SeedAsync();

        var response = await _client.PutAsJsonAsync(
            $"/api/v1/items/{id}/rating", new { verdict = "watch", reasons = new[] { "needed_the_detail", "not_my_interest" }, words = "The proof matters.", watched = true }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rating = await JsonAsync(response);
        Assert.Equal((id, "A talk", "A channel", "video", 600), (
            rating.GetProperty("itemId").GetString(), rating.GetProperty("title").GetString(), rating.GetProperty("maker").GetString(),
            rating.GetProperty("contentKind").GetString(), rating.GetProperty("durationSeconds").GetInt32()));
        Assert.Equal(("watch", "The proof matters.", true), (rating.GetProperty("verdict").GetString(), rating.GetProperty("words").GetString(), rating.GetProperty("watched").GetBoolean()));
        Assert.Equal(["needed_the_detail", "not_my_interest"], rating.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(("skip", "Nothing new."), (rating.GetProperty("suggested").GetProperty("verdict").GetString(), rating.GetProperty("suggested").GetProperty("reason").GetString()));
        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa", rating.GetProperty("videoUrl").GetString());

        var item = await ItemAsync(id);
        Assert.Equal(("skip", "watch", true), (item.GetProperty("verdict").GetString(), item.GetProperty("ownersVerdict").GetString(), item.GetProperty("watched").GetBoolean()));
        Assert.Equal(rating.GetProperty("id").GetString(), item.GetProperty("gist").GetProperty("rating").GetProperty("id").GetString());
        var listed = (await _client.GetFromJsonAsync<JsonElement>("/api/v1/items", Ct)).GetProperty("items")[0];
        Assert.Equal("watch", listed.GetProperty("ownersVerdict").GetString());

        // Replaces everything, except the watched mark when that is left out.
        var replaced = await JsonAsync(await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skim" }, Ct));
        Assert.Equal(0, replaced.GetProperty("reasons").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("words").ValueKind);
        Assert.True(replaced.GetProperty("watched").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/v1/items/{id}/rating", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/v1/items/{id}/rating", Ct)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ItemAsync(id)).GetProperty("ownersVerdict").ValueKind);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"verdict\":\"Skip\"}")]
    [InlineData("{\"verdict\":\"maybe\"}")]
    [InlineData("{\"verdict\":\"skip\",\"reasons\":[\"boring\"]}")]
    [InlineData("{\"verdict\":\"skip\",\"suggestionId\":\"01JD0000000000000000000000\"}")]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task What_is_no_rating_is_400(string body)
    {
        var id = await SeedAsync();

        var response = await _client.PutAsync($"/api/v1/items/{id}/rating", new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invalid_request", (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Words_over_the_limit_are_400_and_unknown_or_unfinished_items_404_and_409()
    {
        var id = await SeedAsync();
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var failed = (await JsonAsync(await _client.PostAsJsonAsync("/api/v1/items", new { url = "https://youtu.be/fffffffffff" }, Ct))).GetProperty("item").GetProperty("id").GetString()!;
        await _app.WaitForItemAsync(failed, i => i.Status == ItemStatus.Failed, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip", words = new string('x', 501) }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync("/api/v1/items/01JD0000000000000000000000/rating", new { verdict = "skip" }, Ct)).StatusCode);
        var conflict = await _client.PutAsJsonAsync($"/api/v1/items/{failed}/rating", new { verdict = "skip" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("not_finished", (await JsonAsync(conflict)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_watched_mark_can_be_set_and_removed_without_a_rating()
    {
        var id = await SeedAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PutAsync($"/api/v1/items/{id}/watched", null, Ct)).StatusCode);
        Assert.True((await ItemAsync(id)).GetProperty("watched").GetBoolean());
        Assert.Equal(JsonValueKind.Null, (await ItemAsync(id)).GetProperty("gist").GetProperty("rating").ValueKind);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/v1/items/{id}/watched", Ct)).StatusCode);
        Assert.False((await ItemAsync(id)).GetProperty("watched").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsync("/api/v1/items/01JD0000000000000000000000/watched", null, Ct)).StatusCode);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("?forgetRating=false", true)]
    [InlineData("?forgetRating=true", false)]
    public async Task Deleting_keeps_the_rating_unless_told_otherwise_and_the_item_is_gone_either_way(string query, bool kept)
    {
        var id = await SeedAsync();
        await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip" }, Ct);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/v1/items/{id}{query}", Ct)).StatusCode);

        foreach (var path in new[] { string.Empty, "/transcript" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/items/{id}{path}", Ct)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/v1/items/{id}/rating", Ct)).StatusCode);
        Assert.Equal(0, (await _client.GetFromJsonAsync<JsonElement>("/api/v1/items", Ct)).GetProperty("items").GetArrayLength());
        Assert.Equal(kept, await _app.Services.GetRequiredService<ITasteRepository>().GetRatingAsync(id, Ct) is not null);
    }

    [Fact]
    public async Task A_duplicate_submission_shows_what_the_owner_said()
    {
        var id = await SeedAsync();
        await _client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "watch" }, Ct);

        var again = await JsonAsync(await _client.PostAsJsonAsync("/api/v1/items", new { url = "https://youtu.be/aaaaaaaaaaa" }, Ct));

        Assert.True(again.GetProperty("duplicate").GetBoolean());
        Assert.Equal(("skip", "watch"), (again.GetProperty("item").GetProperty("verdict").GetString(), again.GetProperty("item").GetProperty("ownersVerdict").GetString()));
    }
}
