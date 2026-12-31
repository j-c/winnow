using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Search;

/// <summary>What is searched for is in no log, no answer about a mistake and nothing that is stored, and no model is told it (009 FR-008, FR-022).</summary>
public sealed class PrivacyTests : IDisposable
{
    private const string Secret = "Secretword";
    private readonly WinnowAppFactory _app = new WinnowAppFactory().WithSetting("Logging:LogLevel:Default", "Trace");

    public void Dispose() => _app.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    [Fact]
    public async Task A_word_is_nowhere_after_a_right_a_wrong_and_a_broken_request()
    {
        _app.UseKestrel(0); // with its own log, as in production
        _app.StartServer();
        using var browser = new HttpClient { BaseAddress = new Uri(_app.ServerAddress) };
        await _app.StoreAsync([new("Rye bread", Tldr: "Bread.")], cancellationToken: Ct);

        Assert.Equal(0, (await browser.SearchAsync(new { words = Secret }, Ct)).Found.Exact);
        Assert.Equal(0, (await browser.SearchAsync(new { words = "bread", item = Secret }, Ct)).Found.Exact);
        Assert.Equal(0, (await browser.SearchAsync(new { tags = new[] { Secret } }, Ct)).Found.Exact);
        foreach (var body in new[] { $"{{\"tags\": [\"{Secret}\"]}}", $"{{\"like\": \"{Secret}\"}}" })
        {
            Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/api/v1/tags/search", Json(body), Ct)).StatusCode);
        }

        foreach (var body in new[] { $"{{\"tags\": \"{Secret}\"}}", $"{{\"verdicts\": [\"{Secret}\"]}}", $"{{\"words\": [\"{Secret}\"]}}", $"{{\"cursor\": \"{Secret}\"}}", $"{{\"{Secret}\": tru}}", $"{{\"words\": \"{Secret}", $"{{\"words\": \"{Secret.PadRight(1001, 'x')}\"}}" })
        {
            foreach (var path in new[] { "/api/v1/items/search", "/api/v1/tags/search" })
            {
                var refused = await browser.PostAsync(path, Json(body.Replace("cursor", path.Contains("tags") ? "limit" : "cursor", StringComparison.Ordinal)), Ct);
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
                Assert.DoesNotContain(Secret, await refused.Content.ReadAsStringAsync(Ct));
            }
        }

        Assert.Contains("/api/v1/items/search", _app.Logs.All); // requests are logged, only not what they are about
        Assert.DoesNotContain(Secret, _app.Logs.All, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_app.Llm.Requests);
        foreach (var file in Directory.GetFiles(_app.DataDirectory, "*", SearchOption.AllDirectories))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.Latin1);
            Assert.DoesNotContain(Secret, await reader.ReadToEndAsync(Ct), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task A_word_is_nowhere_when_the_database_fails()
    {
        _app.UseKestrel(0);
        _app.StartServer();
        using var browser = new HttpClient { BaseAddress = new Uri(_app.ServerAddress) };
        await browser.SearchAsync(new { words = Secret }, Ct);
        await using (var db = await _app.Services.GetRequiredService<IDbContextFactory<WinnowDbContext>>().CreateDbContextAsync(Ct))
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Items\" RENAME TO \"Away\"", Ct);
        }

        var failed = await browser.PostAsync("/api/v1/items/search", Json($"{{\"words\": \"{Secret}\"}}"), Ct);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain(Secret, await failed.Content.ReadAsStringAsync(Ct));
        Assert.Contains("no such table", _app.Logs.All);
        Assert.DoesNotContain(Secret, _app.Logs.All, StringComparison.OrdinalIgnoreCase);
    }
}
