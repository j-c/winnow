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
/// Nothing polls: the browser holds one connection and the server pushes. With <c>?view=check</c> it is the progress of the check of the
/// owner's taste instead (003 FR-033): one <c>check</c> event per change, and <c>finished</c> when it has ended.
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
        CheckViewLoader checks,
        FragmentRenderer renderer,
        IOptions<WinnowOptions> options,
        TimeProvider time)
    {
        var ct = context.RequestAborted;
        var check = context.Request.Query["view"] == "check";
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
            if (check)
            {
                if (await WriteCheckAsync())
                {
                    await FollowAsync(change => change.Kind == ItemChangeKind.CheckProgress ? WriteCheckAsync() : Task.FromResult(true));
                }

                return;
            }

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

            await FollowAsync(async change =>
            {
                if (change.Kind == ItemChangeKind.Updated && await loader.LoadAsync(change.ItemId, ct) is { } view)
                {
                    await WriteItemAsync(response, change.ItemId, await render(view), ct);
                    await WriteFinishedAsync(view);
                }

                return true;
            });
        }
        catch (OperationCanceledException)
        {
            // The browser went away: nothing to clean up beyond disposing the subscription.
        }

        // Hands every change to the page's handler, with heartbeats between, until the handler has nothing left to wait for.
        async Task FollowAsync(Func<ItemChange, Task<bool>> handle)
        {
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

                    if (!await handle(changes.Current))
                    {
                        break;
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

        // Returns false once the check has ended.
        async Task<bool> WriteCheckAsync()
        {
            var view = await checks.LoadAsync(ct);
            await WriteEventAsync(response, "check", await renderer.RenderCheckAsync(view), ct);
            if (view.Running is not null)
            {
                return true;
            }

            await WriteEventAsync(response, "finished", string.Empty, ct);
            return false;
        }

        // An item page has nothing left to wait for once its gist and suggestion are there. It closes the stream on this event, so a later
        // reconnect does not redraw (and collapse) what is being read.
        async Task WriteFinishedAsync(ItemView view)
        {
            if (!rows && view.Item.Status == ItemStatus.Done && view.Item.IsSettled && watched.Contains(view.Item.Id))
            {
                await WriteEventAsync(response, "finished", string.Empty, ct);
            }
        }
    }

    private static Task WriteItemAsync(HttpResponse response, string itemId, string html, CancellationToken ct) => WriteEventAsync(response, "item-" + itemId, html, ct);

    private static async Task WriteEventAsync(HttpResponse response, string name, string html, CancellationToken ct)
    {
        var message = new StringBuilder().Append("event: ").Append(name).Append('\n');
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
