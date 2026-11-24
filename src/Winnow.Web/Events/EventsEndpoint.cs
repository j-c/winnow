using System.Text;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;
using Winnow.Web.Components;
using Winnow.Web.Rendering;

namespace Winnow.Web.Events;

/// <summary>
/// <c>GET /events</c>: a server-sent event stream. On connect, the current state of every unfinished item; then one
/// <c>item-{id}</c> event with the item's HTML fragment per change; and a comment as a heartbeat (research R8).
/// Nothing polls: the browser holds one connection and the server pushes.
/// </summary>
public static class EventsEndpoint
{
    public static IEndpointRouteBuilder MapEvents(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/events", HandleAsync);
        return routes;
    }

    private static async Task HandleAsync(
        HttpContext context,
        IItemEvents events,
        IItemRepository items,
        ItemViewLoader loader,
        FragmentRenderer renderer,
        IOptions<WinnowOptions> options,
        TimeProvider time)
    {
        var ct = context.RequestAborted;
        // ?view=rows is the home page: the same events, drawn as compact library rows.
        var rows = context.Request.Query["view"] == "rows";
        Func<ItemView, Task<string>> render = rows ? renderer.RenderRowAsync : renderer.RenderItemAsync;
        var response = context.Response;
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";
        await response.Body.FlushAsync(ct);

        // Subscribe before taking the snapshot so a change in between is not lost.
        using var subscription = events.Subscribe();
        try
        {
            await WriteCommentAsync(response, "connected", ct);
            foreach (var unfinished in await items.ListUnfinishedAsync(ct))
            {
                await WriteItemAsync(response, unfinished.Id, await render(await loader.LoadAsync(unfinished, ct)), ct);
            }

            // Not disposed: the subscription (disposed below) completes the channel, and the channel enumerator rejects DisposeAsync.
            var changes = subscription.ReadAllAsync(ct).GetAsyncEnumerator(ct);
            using var heartbeat = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.EventHeartbeatSeconds), time);
            var nextChange = changes.MoveNextAsync().AsTask();
            var nextBeat = heartbeat.WaitForNextTickAsync(ct).AsTask();
            while (true)
            {
                var finished = await Task.WhenAny(nextChange, nextBeat);
                if (finished == nextChange)
                {
                    if (!await nextChange)
                    {
                        break;
                    }

                    var change = changes.Current;
                    if (change.Kind == ItemChangeKind.Updated && await loader.LoadAsync(change.ItemId, ct) is { } view)
                    {
                        await WriteItemAsync(response, change.ItemId, await render(view), ct);
                    }

                    nextChange = changes.MoveNextAsync().AsTask();
                }
                else
                {
                    if (!await nextBeat)
                    {
                        break;
                    }

                    await WriteCommentAsync(response, "keep-alive", ct);
                    nextBeat = heartbeat.WaitForNextTickAsync(ct).AsTask();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The browser went away: nothing to clean up beyond disposing the subscription.
        }
    }

    private static async Task WriteItemAsync(HttpResponse response, string itemId, string html, CancellationToken ct)
    {
        var message = new StringBuilder().Append("event: item-").Append(itemId).Append('\n');
        foreach (var line in html.ReplaceLineEndings("\n").Split('\n'))
        {
            message.Append("data: ").Append(line).Append('\n');
        }

        message.Append('\n');
        await response.WriteAsync(message.ToString(), ct);
        await response.Body.FlushAsync(ct);
    }

    private static async Task WriteCommentAsync(HttpResponse response, string text, CancellationToken ct)
    {
        await response.WriteAsync($": {text}\n\n", ct);
        await response.Body.FlushAsync(ct);
    }
}
