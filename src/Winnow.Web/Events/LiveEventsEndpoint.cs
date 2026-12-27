using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;
using Winnow.Web.Api;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Events;

/// <summary>
/// <c>GET /api/v1/events</c>: what changes from now on, as server-sent events with JSON data (spec 004, contracts/api.md). There is no
/// snapshot: a client reads what it shows after each <c>ready</c>, and so does the same after a lost connection as at the start.
/// </summary>
public static class LiveEventsEndpoint
{
    public static IEndpointRouteBuilder MapLiveEvents(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/events", (HttpContext context, LiveEvents events) =>
            {
                context.Response.Headers["X-Accel-Buffering"] = "no";
                return Results.ServerSentEvents(events.FollowAsync(context.RequestAborted));
            })
            .WithName("followChanges")
            .WithTags("Live changes")
            .Produces<ItemSummary>(StatusCodes.Status200OK, "text/event-stream")
            .Produces<Problem>(StatusCodes.Status401Unauthorized, "application/problem+json");
        return routes;
    }
}

public sealed class LiveEvents(
    IItemEvents events, IItemRepository items, ItemViewLoader loader, CheckViewLoader checks, InterfaceVersion version, IOptions<WinnowOptions> options, TimeProvider time)
{
    public async IAsyncEnumerable<SseItem<object>> FollowAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var heartbeatSeconds = options.Value.EventHeartbeatSeconds;

        // Subscribed before the client is told to read what it shows, so that no change falls between the two.
        using var subscription = events.Subscribe();
        using var heartbeat = new PeriodicTimer(TimeSpan.FromSeconds(heartbeatSeconds), time);
        yield return new SseItem<object>(new Ready(heartbeatSeconds, version.Value, options.Value.WatchedAfterSeconds), "ready");

        // Not disposed: the subscription completes the channel, and the channel's enumerator refuses to be disposed while it waits.
        var changes = subscription.ReadAllAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);
        var nextChange = changes.MoveNextAsync().AsTask();
        var nextBeat = heartbeat.WaitForNextTickAsync(cancellationToken).AsTask();
        while (true)
        {
            var next = await Task.WhenAny(nextChange, nextBeat);
            if (!next.IsCompletedSuccessfully)
            {
                yield break; // the client went away
            }

            if (next == nextBeat)
            {
                yield return new SseItem<object>(new Alive(), "alive");
                nextBeat = heartbeat.WaitForNextTickAsync(cancellationToken).AsTask();
                continue;
            }

            if (await DescribeAsync(changes.Current, cancellationToken) is { } described)
            {
                yield return described;
            }

            nextChange = changes.MoveNextAsync().AsTask();
        }
    }

    /// <summary>The state as it is now, which may be newer than the change. Null when the item is gone by now: that is announced by itself.</summary>
    private async Task<SseItem<object>?> DescribeAsync(ItemChange change, CancellationToken ct)
    {
        switch (change.Kind)
        {
            case ItemChangeKind.Deleted:
                return new SseItem<object>(new DeletedItem(change.ItemId), "deleted");
            case ItemChangeKind.CheckProgress:
                return new SseItem<object>(new CheckProgress((await checks.LoadRunningAsync(ct))?.ToRunning()), "check");
            default:
                if (await items.GetAsync(change.ItemId, ct) is not { } item)
                {
                    return null;
                }

                var row = (await loader.LoadRowsAsync([item], ct))[0];
                return new SseItem<object>(row.Item.ToSummary(row.Suggestion, row.Rating), "item");
        }
    }
}
