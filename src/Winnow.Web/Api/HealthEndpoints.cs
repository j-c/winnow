using Winnow.Core.Abstractions;

namespace Winnow.Web.Api;

public static class HealthEndpoints
{
    /// <summary>Unauthenticated; reveals nothing but healthy or not (FR-036).</summary>
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/healthz", async (IDatabaseHealth database, CancellationToken ct) =>
            await database.IsHealthyAsync(ct)
                ? Results.Json(new { status = "healthy" })
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
            .AllowAnonymous();
        return routes;
    }
}
