using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Winnow.TestSupport;

/// <summary>
/// A small OpenID Connect provider on a loopback port: discovery, authorize (it signs in as <see cref="Claims"/> at once, unless it
/// <see cref="Asks"/>), token (checks the PKCE verifier and client secret), and JWKS.
/// </summary>
public sealed class FakeOidcProvider : IAsyncDisposable
{
    public const string ClientId = "winnow-test";
    public const string ClientSecret = "oidc-client-SECRET-xyz";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;
    private readonly ConcurrentDictionary<string, PendingCode> _codes = new();
    private WebApplication? _app;

    public FakeOidcProvider()
    {
        _key = new RsaSecurityKey(_rsa) { KeyId = "test-key" };
    }

    /// <summary>The claims put in the ID token; change them before the sign-in.</summary>
    public Dictionary<string, object> Claims { get; } = new()
    {
        ["sub"] = "user-1",
        ["email"] = "owner@example.com",
        ["email_verified"] = true,
    };

    /// <summary>Advertise an end-session endpoint in discovery (off by default: many providers have none).</summary>
    public bool AdvertiseEndSession { get; set; }

    /// <summary>Shows a page with the button "Continue" first, as a provider does that does not know the owner yet.</summary>
    public bool Asks { get; set; }

    /// <summary>The name of this machine in <see cref="Authority"/>. For browsers <c>localhost</c> is another website than <c>127.0.0.1</c>.</summary>
    public string Host { get; init; } = "127.0.0.1";

    public string Authority { get; private set; } = string.Empty;

    /// <summary>Every authorize request seen: its query values.</summary>
    public List<Dictionary<string, string>> AuthorizeRequests { get; } = [];

    /// <summary>Token requests that failed the PKCE or client checks.</summary>
    public List<string> TokenFailures { get; } = [];

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _app.MapGet("/.well-known/openid-configuration", () =>
        {
            var document = new Dictionary<string, object>
            {
                ["issuer"] = Authority,
                ["authorization_endpoint"] = Authority + "/authorize",
                ["token_endpoint"] = Authority + "/token",
                ["jwks_uri"] = Authority + "/jwks",
                ["response_types_supported"] = new[] { "code" },
                ["subject_types_supported"] = new[] { "public" },
                ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
                ["code_challenge_methods_supported"] = new[] { "S256" },
            };
            if (AdvertiseEndSession)
            {
                document["end_session_endpoint"] = Authority + "/end-session";
            }

            return Results.Json(document);
        });
        _app.MapGet("/jwks", () =>
        {
            var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(_rsa.ExportParameters(false)) { KeyId = "test-key" });
            return Results.Json(new { keys = new[] { new { kty = "RSA", use = "sig", alg = "RS256", kid = "test-key", n = jwk.N, e = jwk.E } } });
        });
        _app.MapGet("/authorize", (HttpContext context) =>
        {
            var query = context.Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString());
            if (Asks && !query.Remove("agreed"))
            {
                var fields = string.Concat(query.Select(q => $"<input type=\"hidden\" name=\"{q.Key}\" value=\"{WebUtility.HtmlEncode(q.Value)}\">"));
                return Results.Content(
                    $"<!doctype html><title>Provider</title><form action=\"/authorize\">{fields}<button name=\"agreed\" value=\"yes\">Continue</button></form>", "text/html");
            }

            AuthorizeRequests.Add(query);
            var code = Guid.NewGuid().ToString("N");
            _codes[code] = new PendingCode(query.GetValueOrDefault("code_challenge"), query.GetValueOrDefault("nonce"), query.GetValueOrDefault("redirect_uri"));
            var redirect = query["redirect_uri"] + (query["redirect_uri"].Contains('?') ? "&" : "?")
                + "code=" + code + "&state=" + Uri.EscapeDataString(query["state"]);
            return Results.Redirect(redirect);
        });
        _app.MapGet("/end-session", (string post_logout_redirect_uri, string? state) =>
            Results.Redirect(post_logout_redirect_uri + (state is null ? "" : "?state=" + Uri.EscapeDataString(state))));
        _app.MapPost("/token", async (HttpContext context) =>
        {
            var form = await context.Request.ReadFormAsync();
            if (!_codes.TryRemove(form["code"].ToString(), out var pending))
            {
                return Fail("unknown code");
            }

            if (form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
            {
                return Fail("bad client credentials");
            }

            var verifier = form["code_verifier"].ToString();
            var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            if (pending.Challenge is null || challenge != pending.Challenge)
            {
                return Fail("PKCE verification failed");
            }

            if (form["redirect_uri"] != pending.RedirectUri)
            {
                return Fail("redirect_uri mismatch");
            }

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = Authority,
                Audience = ClientId,
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256),
                Claims = new Dictionary<string, object>(Claims) { ["nonce"] = pending.Nonce ?? string.Empty },
            };
            var idToken = new JsonWebTokenHandler().CreateToken(descriptor);
            return Results.Json(new { token_type = "Bearer", access_token = "access-" + Guid.NewGuid().ToString("N"), id_token = idToken, expires_in = 300 });

            IResult Fail(string reason)
            {
                TokenFailures.Add(reason);
                return Results.Json(new { error = "invalid_grant", error_description = reason }, statusCode: 400);
            }
        });
        await _app.StartAsync();
        Authority = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/').Replace("127.0.0.1", Host, StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        _rsa.Dispose();
    }

    private sealed record PendingCode(string? Challenge, string? Nonce, string? RedirectUri);
}

public static class ProviderCopy
{
    /// <summary>A copy of Winnow that signs in through this provider and admits one identity.</summary>
    public static WinnowAppFactory WithProvider(this WinnowAppFactory app, FakeOidcProvider provider, string publicBaseUrl, string claim = "sub", string value = "user-1") => app
        .WithSetting("Auth:Mode", "oidc")
        .WithSetting("Auth:Oidc:Authority", provider.Authority)
        .WithSetting("Auth:Oidc:ClientId", FakeOidcProvider.ClientId)
        .WithSetting("Auth:Oidc:ClientSecret", FakeOidcProvider.ClientSecret)
        .WithSetting("Auth:Oidc:AllowedClaim", claim)
        .WithSetting("Auth:Oidc:AllowedValue", value)
        .WithSetting("Winnow:PublicBaseUrl", publicBaseUrl)
        .SyncClockWithBrowser();
}
