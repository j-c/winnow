using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Winnow.Core.Search;

namespace Winnow.Infrastructure.Processing;

/// <summary>
/// Reads the library for the search when Winnow starts, so that the first search does not wait for it. Winnow answers meanwhile, and a
/// search that comes earlier waits for the same reading. If it fails, the next search tries again.
/// </summary>
public sealed class SearchWarmUp(LibrarySearch search, ILogger<SearchWarmUp> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            logger.LogInformation("The search knows {Count} item(s)", await search.PrepareAsync(stoppingToken));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only its type: a message could have something of a gist in it.
            logger.LogWarning("The library could not be read for the search ({Reason}). The next search tries again", ex.GetType().Name);
        }
        catch (OperationCanceledException)
        {
            // Winnow stops.
        }
    }
}
