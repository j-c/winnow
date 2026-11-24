using System.Net;
using Microsoft.AspNetCore.Identity;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Auth;

internal static class AuthTestHelpers
{
    public const string Username = "owner";
    public const string Password = "correct horse battery staple";
    public const string SessionCookie = "winnow.session";

    public static string Hash(string password) => new PasswordHasher<string>().HashPassword("winnow", password);

    /// <summary>An app in <c>forms</c> mode with the standard test credentials.</summary>
    public static WinnowAppFactory FormsApp(string? publicBaseUrl = null)
    {
        var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "forms")
            .WithSetting("Auth:Forms:Username", Username)
            .WithSetting("Auth:Forms:PasswordHash", Hash(Password));
        app.SyncClockWithBrowser();
        return publicBaseUrl is null ? app : app.WithSetting("Winnow:PublicBaseUrl", publicBaseUrl);
    }

    /// <summary>
    /// The test client's cookie jar uses the real clock but the app uses the fake one (January 2026), so a session cookie
    /// would arrive already expired. Put the fake clock at the real time.
    /// </summary>
    public static WinnowAppFactory SyncClockWithBrowser(this WinnowAppFactory app)
    {
        app.Time.SetUtcNow(DateTimeOffset.UtcNow);
        return app;
    }

    public static string Flatten(Exception ex)
    {
        var parts = new List<string>();
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            parts.Add(current.Message);
        }

        return string.Join(" | ", parts);
    }

    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string? returnUrl = null, string username = Username, string password = Password)
    {
        var token = await client.GetTokenAsync("/login", TestContext.Current.CancellationToken);
        return await client.PostFormAsync(
            "/login",
            [new("Username", username), new("Password", password), new("returnUrl", returnUrl ?? string.Empty)],
            token,
            TestContext.Current.CancellationToken);
    }

    public static string? SetCookieFor(this HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.FirstOrDefault(v => v.StartsWith(name + "=", StringComparison.Ordinal)) : null;

    /// <summary>The session cookie's value from a login response, as a <c>Cookie</c> header value.</summary>
    public static string SessionCookieHeader(this HttpResponseMessage response)
    {
        var setCookie = response.SetCookieFor(SessionCookie) ?? throw new InvalidOperationException("No session cookie was set.");
        return setCookie[..setCookie.IndexOf(';')];
    }

    public static bool IsRedirectTo(this HttpResponseMessage response, string pathAndQuery) =>
        response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location?.OriginalString.EndsWith(pathAndQuery, StringComparison.Ordinal) == true;
}
