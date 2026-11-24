using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Api;

public sealed class HealthTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Healthz_returns_200_with_only_a_status()
    {
        using var client = _app.CreateClient();

        var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(body);
        var property = Assert.Single(json.RootElement.EnumerateObject());
        Assert.Equal("status", property.Name);
        Assert.Equal("healthy", property.Value.GetString());
    }

    [Fact]
    public async Task Healthz_returns_503_when_the_database_is_unavailable()
    {
        using var client = _app.CreateClient();
        var factory = _app.Services.GetRequiredService<IDbContextFactory<WinnowDbContext>>();
        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE Items", TestContext.Current.CancellationToken);
        }

        var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("Items", body);
    }

    [Fact]
    public async Task US5_S10_Healthz_is_reachable_without_a_session_in_forms_mode_and_reveals_nothing_else()
    {
        using var app = Auth.AuthTestHelpers.FormsApp();
        using var client = app.CreateClient();

        var response = await client.GetAsync("/healthz", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"status":"healthy"}""", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
