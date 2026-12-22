using System.Text;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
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
    private const int MaxWatchedItems = 100;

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
        // ?item={id} (repeatable): items the page shows as unfinished.
        var watched = context.Request.Query["item"].OfType<string>().Distinct(StringComparer.Ordinal).Take(MaxWatchedItems).ToList();
        var response = context.Response;
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";

        // Subscribe before the browser learns that the stream is open (it then re-reads what it waits for) and before taking
        // the snapshot, so a change in between is not lost.
        using var subscription = events.Subscribe();
        await response.Body.FlushAsync(ct);
        try
        {
            await WriteCommentAsync(response, "connected", ct);
            var unfinished = await items.ListUnfinishedAsync(ct);
            foreach (var item in unfinished)
            {
                await WriteItemAsync(response, item.Id, await render(await loader.LoadAsync(item, ct)), ct);
            }

            // The page was drawn while these were unfinished. One that finished before this connection (or while it was
            // lost, as phones do in the background) would otherwise never be updated.
            foreach (var id in watched.Except(unfinished.Select(i => i.Id)))
            {
                if (await loader.LoadAsync(id, ct) is { } view)
                {
                    await WriteItemAsync(response, id, await render(view), ct);
                    await WriteFinishedAsync(view);
                }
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
                        await WriteFinishedAsync(view);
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

        // An item page has nothing left to wait for once its gist and suggestion are there. It closes the stream on this event, so a later
        // reconnect does not redraw (and collapse) what is being read.
        async Task WriteFinishedAsync(ItemView view)
        {
            if (!rows && view.Item.Status == ItemStatus.Done && view.Item.IsSettled && watched.Contains(view.Item.Id))
            {
                await response.WriteAsync("event: finished\ndata: \n\n", ct);
                await response.Body.FlushAsync(ct);
            }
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
