using System.Text.Json;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Processing;
using Winnow.Web.Api.Contracts;
using Winnow.Web.Rendering;

namespace Winnow.Web.Api;

/// <summary>
/// <c>/api/v1/taste</c> (contracts/openapi.yaml): what Winnow knows about the owner's taste, with the same abilities as the taste page
/// (003 FR-034). The export is the same file for both.
/// </summary>
public static class TasteEndpoints
{
    private const string ProblemJson = "application/problem+json";
    private const int MaxLimit = 100;

    public static IEndpointRouteBuilder MapTaste(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/taste/export", Export).ExcludeFromDescription();

        var taste = routes.MapGroup("/api/v1/taste");
        taste.WithTags("Taste");

        taste.MapGet("/export", Export)
            .WithName("exportTaste")
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapGet("/description", async (TasteDescriptionService description, CancellationToken ct) => Results.Ok(ToDto(await description.GetAsync(ct))))
            .WithName("getDescription")
            .Produces<Description>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapPut("/description", SaveDescriptionAsync)
            .WithName("saveDescription")
            .Accepts<DescribeRequest>("application/json")
            .Produces<Description>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapDelete("/description", ResetDescriptionAsync)
            .WithName("resetDescription")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapGet("/ratings", ListAsync)
            .WithName("listRatings")
            .Produces<Contracts.RatingPage>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapDelete("/ratings", ForgetAllAsync)
            .WithName("forgetRatings")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapGet("/ratings/{ratingId}", async (string ratingId, ITasteRepository repository, CancellationToken ct) =>
                await FindAsync(ratingId, repository, ct) is { } rating ? Results.Ok(rating) : Problems.NotFound())
            .WithName("getRating")
            .Produces<Contracts.Rating>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        taste.MapPut("/ratings/{ratingId}", CorrectAsync)
            .WithName("correctRating")
            .Accepts<RateRequest>("application/json")
            .Produces<Contracts.Rating>()
            .Produces<Problem>(StatusCodes.Status400BadRequest, ProblemJson)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        taste.MapDelete("/ratings/{ratingId}", async (string ratingId, ITasteRepository repository, CancellationToken ct) =>
                await repository.ForgetRatingAsync(ratingId, ct) ? Results.NoContent() : Problems.NotFound())
            .WithName("forgetRating")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status404NotFound, ProblemJson);

        taste.MapGet("/check", async (CheckViewLoader loader, CancellationToken ct) => Results.Ok((await loader.LoadAsync(ct, alwaysPlan: true)).ToDto()))
            .WithName("getCheck")
            .Produces<TasteCheckStatus>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        taste.MapPost("/check", StartCheckAsync)
            .WithName("startCheck")
            .Produces<TasteCheckStatus>(StatusCodes.Status202Accepted)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson)
            .Produces<Problem>(StatusCodes.Status409Conflict, ProblemJson);

        taste.MapDelete("/check", StopCheckAsync)
            .WithName("stopCheck")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);

        return routes;
    }

    private static async Task<IResult> StartCheckAsync(TasteCheckRunner runner, CheckViewLoader loader, CancellationToken ct) =>
        await runner.TryStartAsync(ct) switch
        {
            CheckStart.Started => Results.Accepted("/api/v1/taste/check", (await loader.LoadAsync(ct, alwaysPlan: true)).ToDto()),
            CheckStart.AlreadyRunning => Problems.CheckRunning(),
            _ => Problems.NothingRated(),
        };

    private static async Task<IResult> StopCheckAsync(TasteCheckRunner runner, CancellationToken ct)
    {
        await runner.StopCheckAsync(ct);
        return Results.NoContent();
    }

    private static IResult Export(TasteExport export) =>
        Results.Stream(output => export.WriteAsync(output, CancellationToken.None), "application/json", export.FileName);

    private static Description ToDto(CurrentTaste taste) => new(taste.Text, taste.IsDefault, taste.DefaultText, taste.DefaultChanged, taste.UpdatedAt);

    private static async Task<IResult> SaveDescriptionAsync(HttpContext context, TasteDescriptionService description, CancellationToken ct)
    {
        DescribeRequest? request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<DescribeRequest>(ct);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return Problems.InvalidRequest("The body must be JSON like {\"text\": \"...\"}.");
        }

        return await description.SaveAsync(request?.Text, ct)
            ? Results.Ok(ToDto(await description.GetAsync(ct)))
            : Problems.InvalidRequest($"The description needs a text of at most {TasteText.MaxLength} characters. DELETE goes back to the default.");
    }

    private static async Task<IResult> ResetDescriptionAsync(TasteDescriptionService description, CancellationToken ct)
    {
        await description.ResetAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ForgetAllAsync(ITasteRepository repository, CancellationToken ct)
    {
        await repository.ForgetAllRatingsAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ListAsync(string? cursor, int? limit, RatingsPageLoader loader, CancellationToken ct)
    {
        var pageSize = limit ?? RatingCursor.DefaultPageSize;
        if (pageSize is < 1 or > MaxLimit)
        {
            return Problems.InvalidRequest($"limit must be between 1 and {MaxLimit}.");
        }

        RatingCursor? before = null;
        if (cursor is not null && !RatingCursor.TryDecode(cursor, out before))
        {
            return Problems.InvalidRequest("The cursor is not valid. Use the nextCursor of the previous page.");
        }

        var page = await loader.LoadAsync(before, pageSize, ct);
        return Results.Ok(new Contracts.RatingPage([.. page.Ratings.Select(r => r.Rating.ToDto(r.Item, r.Answered))], page.NextCursor));
    }

    private static async Task<IResult> CorrectAsync(string ratingId, HttpContext context, RatingService ratings, ITasteRepository repository, CancellationToken ct)
    {
        if (await RatingRequests.ReadAsync(context, ct) is not { } input)
        {
            return Problems.InvalidRequest(RatingRequests.Expected);
        }

        return await ratings.CorrectAsync(ratingId, input, ct) switch
        {
            RateOutcome.Rated => Results.Ok(await FindAsync(ratingId, repository, ct)),
            RateOutcome.NotFound => Problems.NotFound(),
            _ => Problems.InvalidRequest(RatingRequests.Limits),
        };
    }

    private static async Task<Contracts.Rating?> FindAsync(string ratingId, ITasteRepository repository, CancellationToken ct) =>
        (await repository.ListRatedAsync([ratingId], ct)).SingleOrDefault() is { } r ? r.Rating.ToDto(r.Item, r.Answered) : null;
}
