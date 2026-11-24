using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Winnow.Web.Api;

namespace Winnow.Web.Auth;

public static class AuthenticationSetup
{
    public const string CookieScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string OidcScheme = OpenIdConnectDefaults.AuthenticationScheme;
    public const string LoginPath = "/login";
    public const string AccessDeniedPath = "/access-denied";
    public const string AuthErrorPath = "/auth-error";
    public const string SignedOutPath = "/signed-out";

    /// <summary>Registers cookie sessions (and OpenID Connect) for <c>forms</c> and <c>oidc</c>; <c>none</c> registers nothing.</summary>
    public static IServiceCollection AddWinnowAuth(this IServiceCollection services, AuthOptions auth, string? publicBaseUrl)
    {
        services.AddSingleton(auth);
        if (auth.Mode == AuthModes.None)
        {
            return services;
        }

        var secureCookies = publicBaseUrl?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;
        var baseUrl = publicBaseUrl?.TrimEnd('/');
        var builder = services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieScheme;
            options.DefaultSignInScheme = CookieScheme;
            options.DefaultChallengeScheme = auth.Mode == AuthModes.Oidc ? OidcScheme : CookieScheme;
        });

        builder.AddCookie(CookieScheme, cookie =>
        {
            cookie.Cookie.Name = "winnow.session";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
            cookie.ExpireTimeSpan = auth.SessionLifetime;
            cookie.SlidingExpiration = true;
            cookie.ReturnUrlParameter = "returnUrl";
            cookie.Events.OnRedirectToLogin = context =>
            {
                var origin = baseUrl ?? $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}";
                var returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
                context.Response.Redirect(QueryHelpers.AddQueryString(origin + LoginPath, "returnUrl", returnUrl));
                return Task.CompletedTask;
            };
        });

        if (auth.Mode == AuthModes.Oidc)
        {
            builder.AddOpenIdConnect(OidcScheme, oidc => ConfigureOidc(oidc, auth.Oidc, baseUrl!, secureCookies));
        }

        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, WinnowAuthorizationResultHandler>();
        return services;
    }

    private static void ConfigureOidc(OpenIdConnectOptions oidc, OidcAuthOptions settings, string baseUrl, bool secureCookies)
    {
        oidc.Authority = settings.Authority;
        oidc.ClientId = settings.ClientId;
        oidc.ClientSecret = settings.ClientSecret;
        oidc.RequireHttpsMetadata = !settings.Authority!.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        oidc.ResponseType = "code";
        oidc.ResponseMode = "query";
        oidc.UsePkce = true;
        oidc.SaveTokens = false;
        oidc.MapInboundClaims = false;
        oidc.GetClaimsFromUserInfoEndpoint = false;
        oidc.CallbackPath = settings.CallbackPath;
        oidc.SignInScheme = CookieScheme;
        oidc.BackchannelTimeout = TimeSpan.FromSeconds(15);
        oidc.CorrelationCookie.SameSite = SameSiteMode.Lax;
        oidc.NonceCookie.SameSite = SameSiteMode.Lax;
        var securePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
        oidc.CorrelationCookie.SecurePolicy = securePolicy;
        oidc.NonceCookie.SecurePolicy = securePolicy;
        oidc.Scope.Clear();
        foreach (var scope in settings.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            oidc.Scope.Add(scope);
        }

        oidc.Events.OnRedirectToIdentityProvider = context =>
        {
            context.ProtocolMessage.RedirectUri = baseUrl + settings.CallbackPath;
            return Task.CompletedTask;
        };
        oidc.Events.OnTokenValidated = context =>
        {
            if (!AllowedIdentityValidator.IsAllowed(context.Principal!, settings.AllowedClaim, settings.AllowedValue))
            {
                context.Response.Redirect(AccessDeniedPath);
                context.HandleResponse();
            }

            return Task.CompletedTask;
        };
        oidc.Events.OnRemoteFailure = context =>
        {
            context.Response.Redirect(AuthErrorPath);
            context.HandleResponse();
            return Task.CompletedTask;
        };
    }

    public static IApplicationBuilder UseWinnowAuth(this IApplicationBuilder app, AuthOptions auth)
    {
        if (auth.Mode != AuthModes.None)
        {
            app.UseAuthentication();
            app.UseAuthorization();
        }

        return app;
    }
}

/// <summary>Turns "not signed in" into the right answer for each kind of caller (FR-030).</summary>
internal sealed class WinnowAuthorizationResultHandler(ILogger<WinnowAuthorizationResultHandler> logger) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Challenged)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        var path = context.Request.Path;
        if (path.StartsWithSegments("/api"))
        {
            await Problems.Unauthenticated().ExecuteAsync(context);
        }
        else if (path.StartsWithSegments("/events"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        }
        else if (context.Request.Headers.ContainsKey("HX-Request"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["HX-Redirect"] = QueryHelpers.AddQueryString(AuthenticationSetup.LoginPath, "returnUrl", CurrentLocal(context));
        }
        else
        {
            try
            {
                await _default.HandleAsync(next, context, policy, authorizeResult);
            }
            catch (InvalidOperationException ex) when (!context.Response.HasStarted)
            {
                // The identity provider could not be reached to start the sign-in.
                logger.LogWarning(ex, "Sign-in could not start");
                context.Response.Redirect(AuthenticationSetup.AuthErrorPath);
            }
        }
    }

    /// <summary>The page the htmx request came from, as a local path (never an absolute URL).</summary>
    private static string CurrentLocal(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("HX-Current-URL", out StringValues current)
            && Uri.TryCreate(current.ToString(), UriKind.Absolute, out var uri))
        {
            return uri.PathAndQuery;
        }

        return context.Request.Path + context.Request.QueryString;
    }
}
