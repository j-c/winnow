using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>What the owner thinks of a video is nobody else's business (003 FR-028, FR-029), and only the owner gets at it (FR-034).</summary>
public sealed class PrivacyTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();

    public void Dispose() => _app.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Making_a_suggestion_logs_neither_its_reason_nor_the_title_or_maker()
    {
        using var client = _app.CreateClient();
        var good = await _app.SeedGistAsync("aaaaaaaaaaa", "Secret title", "Secret maker", additions: [new(100, "secret part", AdditionKind.Filler)], reason: "Secret reason.", cancellationToken: Ct);
        var bad = await _app.SeedGistAsync("bbbbbbbbbbb", "Secret title", "Secret maker", additions: null, reason: "Secret reason.", cancellationToken: Ct);
        _app.Llm.ReturnsVerdict("skip", "Another secret reason.");
        await client.PostAsync($"/api/v1/items/{good}/suggestion", null, Ct);
        await _app.WaitForItemAsync(good, i => i.SuggestionState == SuggestionState.Ready, Ct);
        _app.Llm.Returns(new AdditionsOutput([new(9000, "secret part", "filler")])).FailsVerdict(LlmErrorKind.InvalidOutput);
        await client.PostAsync($"/api/v1/items/{bad}/suggestion", null, Ct);
        await _app.WaitForItemAsync(bad, i => i.SuggestionState == SuggestionState.Failed, Ct);

        Assert.Contains("Task verdict for item", _app.Logs.All);
        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("I want useful information", _app.Logs.All);
    }

    [Fact]
    public async Task Rating_and_deleting_log_neither_words_reasons_title_nor_maker()
    {
        using var client = _app.CreateClient();
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", "Secret title", "Secret maker", additions: [], reason: "Secret reason.", cancellationToken: Ct);

        await client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip", reasons = new[] { "entertainment_only" }, words = "Secret words", watched = true }, Ct);
        await client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "nonsense", words = "Secret words" }, Ct);
        await client.DeleteAsync($"/api/v1/items/{id}", Ct);

        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("EntertainmentOnly", _app.Logs.All);
    }

    [Fact]
    public async Task Description_and_ratings_go_only_to_the_verdict_step_and_never_into_the_log()
    {
        using var client = _app.CreateClient();
        await _app.Services.GetRequiredService<TasteDescriptionService>().SaveAsync("Secret description", Ct);
        var rated = await _app.SeedGistAsync("aaaaaaaaaaa", "Secret title", "Secret maker", additions: [], cancellationToken: Ct);
        await client.PutAsJsonAsync($"/api/v1/items/{rated}/rating", new { verdict = "skip", words = "Secret words" }, Ct);
        var older = await _app.SeedGistAsync("bbbbbbbbbbb", "Another", "Else", additions: null, cancellationToken: Ct);
        _app.Llm.Returns(new AdditionsOutput([]));

        await client.PostAsync($"/api/v1/items/{older}/suggestion", null, Ct);
        await _app.WaitForItemAsync(older, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Contains("Secret description", _app.Llm.Requests.Single(r => r.Task == "verdict").SystemPrompt);
        Assert.Contains("Secret words", _app.Llm.Requests.Single(r => r.Task == "verdict").UserContent);
        Assert.All(_app.Llm.Requests.Where(r => r.Task != "verdict"), r => Assert.DoesNotContain("secret", r.SystemPrompt + r.UserContent, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Reading_correcting_exporting_and_resetting_log_nothing_of_it()
    {
        using var client = _app.CreateClient();
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", "Secret title", "Secret maker", additions: [], reason: "Secret reason.", cancellationToken: Ct);
        await client.PutAsJsonAsync("/api/v1/taste/description", new { text = "Secret description" }, Ct);
        await client.PutAsJsonAsync("/api/v1/taste/description", new { text = "Secret " + new string('x', 5000) }, Ct);
        await client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip", words = "Secret words" }, Ct);
        Assert.Contains("Secret words", await client.GetStringAsync("/taste/export", Ct));
        Assert.Contains("Secret title", await client.GetStringAsync("/taste", Ct));
        await client.DeleteAsync("/api/v1/taste/ratings", Ct);
        await client.DeleteAsync("/api/v1/taste/description", Ct);

        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_check_logs_neither_the_description_nor_anything_of_what_it_judged()
    {
        using var client = _app.CreateClient();
        await client.PutAsJsonAsync("/api/v1/taste/description", new { text = "Secret description" }, Ct);
        foreach (var video in new[] { "aaaaaaaaaaa", "bbbbbbbbbbb" })
        {
            var id = await _app.SeedGistAsync(video, "Secret title", "Secret maker", additions: video[0] == 'a' ? [] : null, reason: "Secret reason.", cancellationToken: Ct);
            await client.PutAsJsonAsync($"/api/v1/items/{id}/rating", new { verdict = "skip", words = "Secret words" }, Ct);
        }

        await client.PostAsync("/api/v1/taste/check", null, Ct); // one of the two fails: there is no answer for its missing list
        while (!_app.Logs.All.Contains("ended: Finished", StringComparison.Ordinal))
        {
            await Task.Delay(20, Ct);
        }

        Assert.Contains("could not judge item", _app.Logs.All);
        Assert.Contains("Secret title", await client.GetStringAsync("/taste/check", Ct));
        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
    }

    public static TheoryData<string, string> TasteRoutes => new()
    {
        { "GET", "/items/{id}/suggestion" },
        { "POST", "/items/{id}/suggestion" },
        { "POST", "/api/v1/items/{id}/suggestion" },
        { "GET", "/items/{id}/rating" },
        { "POST", "/items/{id}/rating" },
        { "POST", "/items/{id}/rating/remove" },
        { "POST", "/items/{id}/watched" },
        { "PUT", "/api/v1/items/{id}/rating" },
        { "DELETE", "/api/v1/items/{id}/rating" },
        { "PUT", "/api/v1/items/{id}/watched" },
        { "DELETE", "/api/v1/items/{id}/watched" },
        { "GET", "/taste" },
        { "GET", "/taste/export" },
        { "POST", "/taste/description" },
        { "GET", "/taste/description/reset" },
        { "POST", "/taste/description/reset" },
        { "GET", "/taste/ratings?cursor=x" },
        { "GET", "/taste/ratings/clear" },
        { "POST", "/taste/ratings/clear" },
        { "GET", "/taste/ratings/{id}" },
        { "POST", "/taste/ratings/{id}" },
        { "POST", "/taste/ratings/{id}?handler=Remove" },
        { "GET", "/taste/check" },
        { "POST", "/taste/check" },
        { "GET", "/taste/check/stop" },
        { "POST", "/taste/check/stop" },
        { "GET", "/events?view=check" },
        { "GET", "/api/v1/taste/check" },
        { "POST", "/api/v1/taste/check" },
        { "DELETE", "/api/v1/taste/check" },
        { "GET", "/api/v1/taste/export" },
        { "GET", "/api/v1/taste/description" },
        { "PUT", "/api/v1/taste/description" },
        { "DELETE", "/api/v1/taste/description" },
        { "GET", "/api/v1/taste/ratings" },
        { "DELETE", "/api/v1/taste/ratings" },
        { "GET", "/api/v1/taste/ratings/{id}" },
        { "PUT", "/api/v1/taste/ratings/{id}" },
        { "DELETE", "/api/v1/taste/ratings/{id}" },
    };

    [Theory]
    [MemberData(nameof(TasteRoutes))]
    public async Task Every_route_needs_a_session_when_authentication_is_on(string method, string route)
    {
        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        var id = await app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", id, StringComparison.Ordinal)), Ct);

        Assert.Equal(route.StartsWith("/api/", StringComparison.Ordinal) || route.StartsWith("/events", StringComparison.Ordinal) ? HttpStatusCode.Unauthorized : HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(app.Llm.Requests);
    }

    [Theory]
    [MemberData(nameof(TasteRoutes))]
    public async Task Every_unsafe_call_from_a_page_needs_the_antiforgery_token(string method, string route)
    {
        if (method == "GET")
        {
            return;
        }

        using var app = AuthTestHelpers.FormsApp();
        using var client = app.CreateBrowser();
        await client.LoginAsync();
        var id = await app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), route.Replace("{id}", id, StringComparison.Ordinal)) { Content = JsonContent.Create(new { }) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(app.Llm.Requests);
    }
}
