using System.Text.Json;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Api;

/// <summary>
/// Finds items (specs/009-library-search/contracts/api.md). What is searched for comes in the body, because addresses are logged, and no answer
/// about a mistake repeats it (009 FR-022).
/// </summary>
public static class SearchEndpoints
{
    private const string ProblemJson = "application/problem+json";
    private const string Exact = "exact";
    private const string SimilarOnes = "similar";
    private const string Both = "all";
    private const int MaxTags = 20;
    private const int MaxTagLength = 100;
    private const int DefaultTags = 50;
    private const int MostTags = 100;
    private static readonly string[] Fields = ["words", "verdicts", "tags", "untagged", "match", "item", "like", "cursor", "limit"];

    public static IEndpointRouteBuilder MapSearchApi(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/api/v1/items/search", SearchItemsAsync)
            .WithName("searchItems")
            .WithTags("Items")
            .Accepts<ItemSearch>("application/json")
            .Produces<ItemsFound>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);
        routes.MapPost("/api/v1/tags/search", SearchTagsAsync)
            .WithName("searchTags")
            .WithTags("Items")
            .Accepts<TagSearch>("application/json")
            .Produces<TagsFound>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);
        return routes;
    }

    private static async Task<IResult> SearchItemsAsync(HttpContext context, LibrarySearch search, IItemRepository repository, ItemViewLoader loader, CancellationToken ct)
    {
        var (request, wrong) = await ReadAsync<ItemSearch>(context, ct);
        if (request is null)
        {
            return wrong!;
        }

        if (WrongFilter(request.Words, request.Verdicts, request.Tags, request.Untagged, out var filter) is { } refused)
        {
            return refused;
        }

        if (request.Match is not (null or Exact or SimilarOnes))
        {
            return Problems.InvalidRequest($"match can be {Exact} or {SimilarOnes}.");
        }

        if (ItemsEndpoints.WrongPage(request.Cursor, request.Limit, out var before, out var size) is { } page)
        {
            return page;
        }

        var found = await search.FindAsync(filter with { Item = request.Item }, ct);
        var ids = (request.Match == SimilarOnes ? found.Similar : found.Exact).Where(id => before is null || string.CompareOrdinal(id, before) < 0).Take(size + 1).ToList();
        var rows = await loader.LoadRowsAsync(await repository.GetAsync([.. ids.Take(size)], ct), ct);
        var why = await search.ExplainAsync(rows.ToDictionary(r => r.Item.Id, r => r.Item.Status == ItemStatus.Done), filter.Words, ct);
        return Results.Ok(new ItemsFound(
            [.. rows.Select(r => r.Item.ToSummary(r.Suggestion, r.Rating))], ids.Count > size ? LibraryCursor.Encode(ids[size - 1]) : null, new FoundCount(found.Exact.Count, found.Similar.Count),
            why.ToDictionary(w => w.Key, w => new FoundMatch(w.Value.Place.ToWireName(), w.Value.Text, [.. w.Value.Marks.Select(m => new FoundMark(m.Start, m.Length))]))));
    }

    private static async Task<IResult> SearchTagsAsync(HttpContext context, LibrarySearch search, CancellationToken ct)
    {
        var (request, wrong) = await ReadAsync<TagSearch>(context, ct);
        if (request is null)
        {
            return wrong!;
        }

        if (WrongFilter(request.Words, request.Verdicts, request.Tags, request.Untagged, out var filter) is { } refused)
        {
            return refused;
        }

        if (request.Match is not (null or Exact or Both))
        {
            return Problems.InvalidRequest($"match can be {Exact} or {Both}.");
        }

        if (request.Like?.Length > MaxTagLength)
        {
            return Problems.InvalidRequest($"like can have {MaxTagLength} characters at most.");
        }

        if (request.Limit is < 1 or > MostTags)
        {
            return Problems.InvalidRequest($"limit must be between 1 and {MostTags}.");
        }

        var offered = await search.OfferTagsAsync(filter, TypedWords.Read(request.Like), request.Match == Both, ct);
        return Results.Ok(new TagsFound([.. offered.Tags.Take(request.Limit ?? DefaultTags).Select(t => new FoundTag(t.Name, t.Count))], offered.Tags.Count, offered.Untagged));
    }

    /// <summary>What both operations narrow the library by, or the answer to what cannot be asked for.</summary>
    private static IResult? WrongFilter(string? words, IReadOnlyList<string?>? verdicts, IReadOnlyList<string?>? tags, bool? untagged, out Filter filter)
    {
        var wanted = (verdicts ?? []).Select(WireNames.VerdictOf).ToList();
        var mistake =
            words?.Length > TypedWords.MaxLength ? $"words can have {TypedWords.MaxLength} characters at most."
            : wanted.Contains(null) ? "verdicts can have watch, skim and skip."
            : tags?.Count > MaxTags ? $"tags can have {MaxTags} entries at most."
            : tags?.Any(t => t is null || t.Length > MaxTagLength) == true ? $"tags can have texts of {MaxTagLength} characters at most."
            : tags?.Count > 0 && untagged == true ? "tags and untagged cannot be used together."
            : null;
        filter = mistake is not null
            ? new Filter([])
            : new Filter(TypedWords.Read(words))
            {
                Verdicts = [.. wanted.OfType<Verdict>()],
                TagKeys = [.. (tags ?? []).Select(t => TagRules.KeyOf(t!))],
                Untagged = untagged == true,
            };
        return mistake is null ? null : Problems.InvalidRequest(mistake);
    }

    /// <summary>The body, or the answer to one that is not understood. It names the field and nothing else of what was sent.</summary>
    private static async Task<(T? Request, IResult? Wrong)> ReadAsync<T>(HttpContext context, CancellationToken ct)
        where T : class
    {
        var field = default(string);
        try
        {
            if (await context.Request.ReadFromJsonAsync<T>(ct) is { } request)
            {
                return (request, null);
            }
        }
        catch (JsonException ex)
        {
            field = Fields.FirstOrDefault(f => ex.Path == "$." + f || ex.Path?.StartsWith($"$.{f}[", StringComparison.Ordinal) == true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or BadHttpRequestException)
        {
            // Not sent as JSON, or cut off.
        }

        return (null, Problems.InvalidRequest(field is null ? "The body must be JSON like {\"words\": \"bread\"}." : $"{field} cannot be read."));
    }
}
