using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>FR-034: besides files and the pages for signing in and out, the interface uses only what openapi.yaml describes.</summary>
public sealed class US7_OnlyTheApiTests : EveryStateTest
{
    private readonly ConcurrentDictionary<string, bool> _wrong = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _used = new(StringComparer.Ordinal);
    private readonly HashSet<IBrowserContext> _watched = [];

    /// <summary>Browsers ask for these by themselves (008, contracts/adding.md, "Installing").</summary>
    private static readonly string[] ForInstalling = ["/manifest.webmanifest", "/sw.js", "/icon-192.png", "/icon-512.png", "/icon-maskable-512.png"];

    /// <summary>A walk through all states uses every function, and each request is compared.</summary>
    [Theory]
    [EveryEngine]
    public async Task Every_request_of_the_interface_is_a_documented_one(string engine)
    {
        await WalkAsync(engine, Screens.Named(Screens.Laptop), WatchAsync);

        Assert.True(_wrong.IsEmpty, string.Join(Environment.NewLine, _wrong.Keys));
        string[] functions =
            ["followChanges", "listItems", "getItem", "getTranscript", "rateItem", "markWatched", "suggestAgain", "reprocessItem", "getDescription", "listRatings", "getRating", "getCheck", "startCheck", "stopCheck", "submitItem", "searchItems", "searchTags"];
        Assert.Empty(functions.Except(_used.Keys)); // or else the walk has shown too little
    }

    [Theory]
    [EveryEngine]
    public async Task Every_request_on_a_protected_copy_is_a_documented_one(string engine)
    {
        await WalkProtectedAsync(engine, Screens.Named(Screens.Laptop), WatchAsync);

        Assert.True(_wrong.IsEmpty, string.Join(Environment.NewLine, _wrong.Keys));
        Assert.Contains("getSession", _used.Keys);
    }

    /// <summary>Called in the first state, before anything but the first page was asked for.</summary>
    private Task WatchAsync(IPage page, string state)
    {
        if (_watched.Add(page.Context))
        {
            page.Context.Request += (_, request) => Compare(request);
        }

        return Task.CompletedTask;
    }

    private void Compare(IRequest request)
    {
        var url = new Uri(request.Url);
        if (!request.Url.StartsWith(Address, StringComparison.Ordinal))
        {
            return; // pictures of YouTube; everything else fails the test in InterfaceTest
        }

        if (!url.AbsolutePath.StartsWith("/api/", StringComparison.Ordinal))
        {
            var isPage = request.IsNavigationRequest;
            var isFile = request.Method == "GET" && (url.AbsolutePath.StartsWith("/assets/", StringComparison.Ordinal) || url.AbsolutePath.StartsWith("/css/", StringComparison.Ordinal) || url.AbsolutePath.StartsWith("/favicon", StringComparison.Ordinal) || ForInstalling.Contains(url.AbsolutePath));
            if (!isPage && !isFile)
            {
                _wrong[$"{request.Method} {url.PathAndQuery} is neither a file nor a page nor the API"] = true;
            }

            return;
        }

        if (ApiContract.Operations.SingleOrDefault(o => o.Answers(request.Method, url.AbsolutePath)) is not { } operation)
        {
            _wrong[$"{request.Method} {url.AbsolutePath} is not documented"] = true;
            return;
        }

        _used[operation.Id] = true;
        foreach (var name in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')[0]).Except(operation.QueryParameters))
        {
            _wrong[$"{operation.Id} has no parameter {name}"] = true;
        }

        if (request.PostData is { Length: > 0 } sent)
        {
            foreach (var name in JsonDocument.Parse(sent).RootElement.EnumerateObject().Select(p => p.Name).Except(operation.BodyFields))
            {
                _wrong[$"{operation.Id} has no field {name}"] = true;
            }
        }
    }
}
