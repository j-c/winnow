using Microsoft.AspNetCore.Antiforgery;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Api;

/// <summary>What a page needs to know about its session, and the rules for every address under <c>/api</c> (spec 004, contracts/api.md).</summary>
public static class SessionEndpoints
{
    private const string ProblemJson = "application/problem+json";

    public static IEndpointRouteBuilder MapSession(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/v1/session", (HttpContext context, IAntiforgery antiforgery, Build build) =>
            {
                var signedIn = context.User.Identity?.IsAuthenticated == true;
                var token = signedIn ? antiforgery.GetAndStoreTokens(context).RequestToken : null;
                return Results.Ok(new Contracts.Session(signedIn, token, build.Version, build.Commit));
            })
            .WithName("getSession")
            .WithTags("Session")
            .Produces<Contracts.Session>()
            .Produces<Problem>(StatusCodes.Status401Unauthorized, ProblemJson);
        return routes;
    }

    /// <summary>What the API answers belongs to the owner alone and changes all the time, so nothing between here and the reader keeps it.</summary>
    public static IApplicationBuilder UseApiAnswerHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.CacheControl = "no-store";
                    return Task.CompletedTask;
                });
            }

            return next(context);
        });

    /// <summary>Any other address under <c>/api</c> is a 404 problem and never a page. Like the rest it needs a session.</summary>
    public static IEndpointRouteBuilder MapUnknownApiAddresses(this IEndpointRouteBuilder routes)
    {
        routes.MapFallback("/api/{**rest}", () => Problems.NotFound()).ExcludeFromDescription();
        return routes;
    }
}
