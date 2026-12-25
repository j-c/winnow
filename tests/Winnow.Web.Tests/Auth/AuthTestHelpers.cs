using System.Net;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Auth;

internal static class AuthTestHelpers
{
    public const string Username = FormsCopy.Username;
    public const string Password = FormsCopy.Password;
    public const string SessionCookie = "winnow.session";

    /// <summary>An app in <c>forms</c> mode with the standard test credentials.</summary>
    public static WinnowAppFactory FormsApp(string? publicBaseUrl = null)
    {
        var app = new WinnowAppFactory().WithFormsSignIn();
        return publicBaseUrl is null ? app : app.WithSetting("Winnow:PublicBaseUrl", publicBaseUrl);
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
        var token = await client.GetFormTokenAsync("/login", TestContext.Current.CancellationToken);
        return await client.PostFormAsync(
            "/login",
            [new("Username", username), new("Password", password), new("returnUrl", returnUrl ?? string.Empty)],
            token,
            TestContext.Current.CancellationToken);
    }

    public static async Task<HttpResponseMessage> LogoutAsync(this HttpClient client) =>
        await client.PostFormAsync("/logout", [], await client.GetTokenAsync(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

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
