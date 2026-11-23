using System.Net;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Api;

public sealed class StaticAssetsTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData("/css/site.css", "text/css")]
    [InlineData("/lib/htmx/htmx.min.js", "text/javascript")]
    [InlineData("/lib/htmx/sse.min.js", "text/javascript")]
    public async Task Vendored_assets_are_served_locally(string path, string contentType)
    {
        using var client = _app.CreateClient();

        var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(contentType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public void The_stylesheet_has_light_and_dark_tokens_and_touch_targets()
    {
        var css = File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "Winnow.Web", "wwwroot", "css", "site.css"));

        Assert.Contains("prefers-color-scheme: dark", css);
        Assert.Contains("--touch: 44px", css);
        Assert.Contains("min-width: 360px", css);
    }

    [Fact]
    public void The_layout_loads_scripts_from_this_server_only()
    {
        var layout = File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "Winnow.Web", "Pages", "Shared", "_Layout.cshtml"));

        Assert.DoesNotContain("http://", layout);
        Assert.DoesNotContain("https://", layout);
        Assert.Contains("lib/htmx/htmx.min.js", layout);
    }
}
