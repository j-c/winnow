using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Stories;

/// <summary>User story 4: use Winnow programmatically (spec US4 scenarios S1–S3), including the rules when auth is on.</summary>
public sealed class US4_ApiTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }
    }

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private WinnowAppFactory Track(WinnowAppFactory app)
    {
        _disposables.Add(app);
        return app;
    }

    private static CaptionContent Content() => new(
        new VideoDetails("A clip", "A channel", null, 600, null, null),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist() => new(
        "A summary.",
        [new KeyPointOutput("one", 0, null, false), new KeyPointOutput("two", 200, null, false), new KeyPointOutput("three", 400, null, false)],
        "watch",
        "reason",
        "audience");

    private async Task WaitDoneAsync(WinnowAppFactory app, string id)
    {
        var items = app.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + Wait;
        while (DateTime.UtcNow < deadline)
        {
            if ((await items.GetAsync(id, Ct))?.Status == ItemStatus.Done)
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        throw new TimeoutException("The item never finished.");
    }

    private static StringContent Json(string url) => new($$"""{"url":"{{url}}"}""", System.Text.Encoding.UTF8, "application/json");

    [Fact]
    public async Task US4_S1_Submit_poll_and_fetch_the_gist_and_it_matches_what_the_ui_shows()
    {
        var app = Track(new WinnowAppFactory());
        app.Captions.For("aaaaaaaaaaa", CaptionResult.Success(Content()));
        app.Llm.Returns(Gist());
        using var client = app.CreateClient();

        var submitted = await client.PostAsync("/api/v1/items", Json("https://youtu.be/aaaaaaaaaaa"), Ct);
        var id = (await submitted.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitDoneAsync(app, id);
        var item = await client.GetFromJsonAsync<JsonElement>($"/api/v1/items/{id}", Ct);
        var page = await client.GetStringAsync($"/items/{id}", Ct);

        Assert.Equal(HttpStatusCode.Accepted, submitted.StatusCode);
        Assert.Equal("done", item.GetProperty("status").GetString());
        Assert.Contains(item.GetProperty("gist").GetProperty("tldr").GetString()!, page);
        foreach (var point in item.GetProperty("gist").GetProperty("keyPoints").EnumerateArray())
        {
            Assert.Contains(point.GetProperty("text").GetString()!, page);
            Assert.Contains(System.Net.WebUtility.HtmlEncode(point.GetProperty("videoUrl").GetString()!), page);
        }

        Assert.Contains(item.GetProperty("video").GetProperty("title").GetString()!, page);
    }

    [Fact]
    public async Task US4_S1_Validation_and_duplicate_rules_match_the_ui()
    {
        var app = Track(new WinnowAppFactory());
        app.Captions.For("aaaaaaaaaaa", CaptionResult.Success(Content()));
        app.Llm.Returns(Gist());
        using var client = app.CreateBrowser();
        using var api = app.CreateClient();
        var viaUi = (await client.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct)).ItemIdFromRedirect();

        var duplicate = await api.PostAsync("/api/v1/items", Json("https://www.youtube.com/watch?v=aaaaaaaaaaa"), Ct);
        var invalidViaApi = await api.PostAsync("/api/v1/items", Json("https://example.com/x"), Ct);
        var invalidViaUi = await client.SubmitLinkAsync("https://example.com/x", Ct);

        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Equal(viaUi, (await duplicate.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("item").GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, invalidViaApi.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidViaUi.StatusCode);
    }

    [Fact]
    public async Task US4_S3_With_auth_on_every_operation_without_a_session_is_401_and_changes_nothing()
    {
        var app = Track(AuthTestHelpers.FormsApp());
        app.Captions.For("aaaaaaaaaaa", CaptionResult.Success(Content()));
        app.Llm.Returns(Gist());
        using var anonymous = app.CreateBrowser();
        using var owner = app.CreateBrowser();
        await owner.LoginAsync();
        var csrf = await owner.GetTokenAsync("/", Ct);
        using var seeded = new HttpRequestMessage(HttpMethod.Post, "/api/v1/items") { Content = Json("https://youtu.be/aaaaaaaaaaa") };
        seeded.Headers.Add("RequestVerificationToken", csrf);
        var created = await owner.SendAsync(seeded, Ct);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("item").GetProperty("id").GetString()!;
        await WaitDoneAsync(app, id);
        var items = app.Services.GetRequiredService<IItemRepository>();
        var before = (await items.ListNewestFirstAsync(null, 10, Ct)).Count;

        var calls = new (HttpMethod Method, string Path, HttpContent? Body)[]
        {
            (HttpMethod.Post, "/api/v1/items", Json("https://youtu.be/bbbbbbbbbbb")),
            (HttpMethod.Get, "/api/v1/items", null),
            (HttpMethod.Get, $"/api/v1/items/{id}", null),
            (HttpMethod.Get, $"/api/v1/items/{id}/transcript", null),
            (HttpMethod.Post, $"/api/v1/items/{id}/retry", null),
            (HttpMethod.Delete, $"/api/v1/items/{id}", null),
        };
        foreach (var (method, path, body) in calls)
        {
            using var request = new HttpRequestMessage(method, path) { Content = body };
            var response = await anonymous.SendAsync(request, Ct);
            var text = await response.Content.ReadAsStringAsync(Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(response.Headers.Contains("Location"), $"{method} {path} redirected.");
            Assert.Equal("unauthenticated", JsonDocument.Parse(text).RootElement.GetProperty("code").GetString());
            Assert.DoesNotContain("A summary.", text);
        }

        Assert.Equal(before, (await items.ListNewestFirstAsync(null, 10, Ct)).Count);
        Assert.NotNull(await items.GetAsync(id, Ct));
        Assert.Null(await items.GetByVideoIdAsync("bbbbbbbbbbb", Ct));
    }

    [Fact]
    public async Task US4_S3_With_a_session_unsafe_calls_need_the_antiforgery_header()
    {
        var app = Track(AuthTestHelpers.FormsApp());
        app.Captions.For("aaaaaaaaaaa", CaptionResult.Success(Content()));
        app.Llm.Returns(Gist());
        using var owner = app.CreateBrowser();
        await owner.LoginAsync();
        var csrf = await owner.GetTokenAsync("/", Ct);

        var withoutHeader = await owner.PostAsync("/api/v1/items", Json("https://youtu.be/aaaaaaaaaaa"), Ct);
        var wrongHeader = new HttpRequestMessage(HttpMethod.Post, "/api/v1/items") { Content = Json("https://youtu.be/aaaaaaaaaaa") };
        wrongHeader.Headers.Add("RequestVerificationToken", "forged");
        var forged = await owner.SendAsync(wrongHeader, Ct);
        var read = await owner.GetAsync("/api/v1/items", Ct);
        var ok = new HttpRequestMessage(HttpMethod.Post, "/api/v1/items") { Content = Json("https://youtu.be/aaaaaaaaaaa") };
        ok.Headers.Add("RequestVerificationToken", csrf);
        var accepted = await owner.SendAsync(ok, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, withoutHeader.StatusCode);
        Assert.Equal("csrf_failed", JsonDocument.Parse(await withoutHeader.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode); // reads need no token
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
    }

    [Fact]
    public async Task US4_S3_Delete_and_retry_with_a_session_also_need_the_header()
    {
        var app = Track(AuthTestHelpers.FormsApp());
        app.Captions.For("aaaaaaaaaaa", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        using var owner = app.CreateBrowser();
        await owner.LoginAsync();
        var csrf = await owner.GetTokenAsync("/", Ct);
        var items = app.Services.GetRequiredService<SubmissionService>();
        var id = (await items.SubmitAsync("https://youtu.be/aaaaaaaaaaa", Ct)).Item!.Id;

        var deleteWithout = await owner.DeleteAsync($"/api/v1/items/{id}", Ct);
        var retryWithout = await owner.PostAsync($"/api/v1/items/{id}/retry", null, Ct);
        using var deleteWith = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/items/{id}");
        deleteWith.Headers.Add("RequestVerificationToken", csrf);
        var deleted = await owner.SendAsync(deleteWith, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, deleteWithout.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, retryWithout.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task US4_The_openapi_document_is_served_and_needs_a_session_when_auth_is_on()
    {
        var open = Track(new WinnowAppFactory());
        var closed = Track(AuthTestHelpers.FormsApp());
        using var openClient = open.CreateClient();
        using var closedClient = closed.CreateBrowser();

        var served = await openClient.GetAsync("/openapi/v1.json", Ct);
        var refused = await closedClient.GetAsync("/openapi/v1.json", Ct);

        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
    }
}
