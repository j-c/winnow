using Microsoft.AspNetCore.Antiforgery;
using Winnow.Web.Api;

namespace Winnow.Web.Auth;

public static class AntiforgerySetup
{
    public const string HeaderName = "RequestVerificationToken";

    public static IServiceCollection AddWinnowAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(options => options.HeaderName = HeaderName);

    /// <summary>
    /// Razor forms are validated by Razor Pages and htmx sends the token as a header. Unsafe API calls made with a session
    /// cookie need the header too (a browser would send the cookie from another site); with no session there is nothing to forge.
    /// </summary>
    public static IApplicationBuilder UseApiAntiforgery(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api")
                && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
                && context.User.Identity?.IsAuthenticated == true
                && !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
            {
                await Problems.CsrfFailed().ExecuteAsync(context);
                return;
            }

            await next();
        });
}
