using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// A website that is not Winnow, on a server of its own: a page that Playwright makes up counts as one from the internet, and Chromium does
/// not let that ask a server on the same machine for anything. It is at <c>localhost</c> and Winnow at <c>127.0.0.1</c>, which are two sites.
/// </summary>
public sealed class ForeignSite : IAsyncDisposable
{
    private WebApplication? _app;

    public string Address { get; private set; } = string.Empty;

    /// <summary>What stands in its page.</summary>
    public string Html { get; set; } = "<title>Foreign</title>";

    /// <summary>Other addresses that it answers. Set before it starts.</summary>
    public Action<WebApplication>? Answers { get; set; }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _app.MapGet("/", () => Results.Content("<!doctype html>" + Html, "text/html"));
        Answers?.Invoke(_app);
        await _app.StartAsync();
        var port = new Uri(_app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()).Port;
        Address = $"http://localhost:{port}/";
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
