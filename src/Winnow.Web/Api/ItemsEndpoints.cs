using System.Text.Json;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Web.Api.Contracts;
using Winnow.Web.Components;
using Winnow.Web.Rendering;

namespace Winnow.Web.Api;

/// <summary>
/// <c>/api/v1/items</c> (contracts/openapi.yaml): everything the web UI does, through the same services (FR-024).
/// Unauthenticated calls are answered 401 by the authorization handler, never redirected; unsafe calls made with a
/// session cookie need the antiforgery header (see <c>AntiforgerySetup</c>).
/// </summary>
public static class ItemsEndpoints
{
    private const string ProblemJson = "application/problem+json";
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public static IEndpointRouteBuilder MapItemsApi(this IEndpointRouteBuilder routes)
    {
        var items = routes.MapGroup("/api/v1/items");
        items.WithTags("Items");

        items.MapPost("/", SubmitAsync)
            .WithName("submitItem")
            .Produces<SubmitResult>(StatusCodes.Status202Accepted)
            .Produces<SubmitResult>(StatusCodes.Status200OK)
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        items.MapGet("/", ListAsync)
            .WithName("listItems")
            .Produces<ItemPage>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        items.MapGet("/{id}", GetAsync)
            .WithName("getItem")
            .Produces<ItemDetail>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        items.MapDelete("/{id}", DeleteAsync)
            .WithName("deleteItem")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        items.MapGet("/{id}/transcript", GetTranscriptAsync)
            .WithName("getTranscript")
            .Produces<Contracts.Transcript>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        items.MapPost("/{id}/retry", RetryAsync)
            .WithName("retryItem")
            .Produces<ItemSummary>(StatusCodes.Status202Accepted)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson)
            .Produces<Problem>(StatusCodes.Status409Conflict, ProblemJson);

        items.MapPost("/{id}/suggestion", SuggestAgainAsync)
            .WithName("suggestAgain")
            .Produces<ItemDetail>(StatusCodes.Status202Accepted)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson)
            .Produces<Problem>(StatusCodes.Status409Conflict, ProblemJson);

        return routes;
    }

    private static async Task<IResult> SubmitAsync(HttpContext context, SubmissionService submissions, ITasteRepository taste, CancellationToken ct)
    {
        SubmitRequest? request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<SubmitRequest>(ct);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return Problems.InvalidRequest("The body must be JSON like {\"url\": \"https://youtu.be/...\"}.");
        }

        if (request?.Url is not { } url || string.IsNullOrWhiteSpace(url))
        {
            return Problems.InvalidRequest("The \"url\" field is required.");
        }

        var result = await submissions.SubmitAsync(url, ct);
        if (!result.IsValid)
        {
            return Problems.InvalidUrl(result.Error);
        }

        var item = result.Item!;
        var suggestion = result.Duplicate && item.Status == ItemStatus.Done ? await taste.GetSuggestionAsync(item.Id, ct) : null;
        var body = new SubmitResult(result.Duplicate, item.ToSummary(suggestion));
        return result.Duplicate
            ? Results.Ok(body)
            : Results.Accepted($"/api/v1/items/{item.Id}", body);
    }

    private static async Task<IResult> ListAsync(string? cursor, int? limit, IItemRepository repository, ItemViewLoader loader, CancellationToken ct)
    {
        var pageSize = limit ?? DefaultLimit;
        if (pageSize is < 1 or > MaxLimit)
        {
            return Problems.InvalidRequest($"limit must be between 1 and {MaxLimit}.");
        }

        string? before = null;
        if (cursor is not null && !LibraryCursor.TryDecode(cursor, out before))
        {
            return Problems.InvalidRequest("The cursor is not valid. Use the nextCursor of the previous page.");
        }

        var found = await repository.ListNewestFirstAsync(before, pageSize + 1, ct);
        var page = found.Take(pageSize).ToList();
        var rows = await loader.LoadRowsAsync(page, ct);
        return Results.Ok(new ItemPage([.. rows.Select(r => r.Item.ToSummary(r.Suggestion))], found.Count > pageSize ? LibraryCursor.Encode(page[^1].Id) : null));
    }

    private static async Task<IResult> GetAsync(string id, ItemViewLoader loader, CancellationToken ct) =>
        await loader.LoadAsync(id, ct) is { } view ? Results.Ok(ToDetail(view)) : Problems.NotFound();

    private static ItemDetail ToDetail(ItemView view) => view.Item.ToDetail(view.Gist, view.Transcript, view.Suggestion);

    private static async Task<IResult> SuggestAgainAsync(string id, SuggestionService suggestions, ItemViewLoader loader, CancellationToken ct)
    {
        switch (await suggestions.RequestAsync(id, ct))
        {
            case SuggestAgainOutcome.NotFound:
                return Problems.NotFound();
            case SuggestAgainOutcome.NotFinished:
                return Problems.NotFinished();
        }

        return await loader.LoadAsync(id, ct) is { } view ? Results.Accepted($"/api/v1/items/{id}", ToDetail(view)) : Problems.NotFound();
    }

    private static async Task<IResult> DeleteAsync(string id, DeleteService deletes, CancellationToken ct) =>
        await deletes.DeleteAsync(id, ct) ? Results.NoContent() : Problems.NotFound();

    private static async Task<IResult> GetTranscriptAsync(string id, IItemRepository repository, CancellationToken ct) =>
        await repository.GetTranscriptAsync(id, ct) is { } transcript ? Results.Ok(transcript.ToDto()) : Problems.NotFound();

    private static async Task<IResult> RetryAsync(string id, RetryService retries, IItemRepository repository, CancellationToken ct)
    {
        switch (await retries.RetryAsync(id, ct))
        {
            case RetryOutcome.NotFound:
                return Problems.NotFound();
            case RetryOutcome.NotFailed:
                return Problems.NotRetryable();
        }

        var item = await repository.GetAsync(id, ct);
        return item is null ? Problems.NotFound() : Results.Accepted($"/api/v1/items/{id}", item.ToSummary());
    }
}
