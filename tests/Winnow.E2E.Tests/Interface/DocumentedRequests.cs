using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// Compares each request of the interface with openapi.yaml. Besides files and the pages for signing in and out, it uses only what that
/// describes (FR-034).
/// </summary>
internal sealed class DocumentedRequests(Func<string> address)
{
    private readonly ConcurrentDictionary<string, bool> _wrong = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> _used = new(StringComparer.Ordinal);
    private readonly HashSet<IBrowserContext> _watched = [];

    /// <summary>Browsers ask for these by themselves (008, contracts/adding.md, "Installing").</summary>
    private static readonly string[] ForInstalling = ["/manifest.webmanifest", "/sw.js", "/icon-192.png", "/icon-512.png", "/icon-maskable-512.png"];

    /// <summary>What was asked for and is described nowhere.</summary>
    public IEnumerable<string> Wrong => _wrong.Keys;

    /// <summary>The operations of the API that were used.</summary>
    public IEnumerable<string> Used => _used.Keys;

    /// <summary>To be called in the first state of a walk, before anything but the first page was asked for.</summary>
    public void Watch(IPage page)
    {
        if (_watched.Add(page.Context))
        {
            page.Context.Request += (_, request) => Compare(request);
        }
    }

    private void Compare(IRequest request)
    {
        var url = new Uri(request.Url);
        if (!request.Url.StartsWith(address(), StringComparison.Ordinal))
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
