using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Winnow.Web.Auth;

namespace Winnow.Web.Pages.Account;

/// <summary>
/// <c>/login</c>. In <c>forms</c> mode a username and password form; in <c>oidc</c> mode it starts the sign-in at the
/// identity provider; in <c>none</c> mode there is nothing to sign in to.
/// </summary>
[AllowAnonymous]
public sealed class LoginModel(AuthOptions auth, LoginAttempts attempts) : PageModel
{
    private const string GenericError = "Incorrect username or password.";
    private static readonly string DummyHash = new PasswordHasher<string>().HashPassword("winnow", "not-the-password");

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public string? Username { get; set; }

    [BindProperty]
    public string? Password { get; set; }

    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        return auth.Mode switch
        {
            AuthModes.Oidc => Challenge(new AuthenticationProperties { RedirectUri = LocalReturnUrl() }, AuthenticationSetup.OidcScheme),
            AuthModes.Forms when User.Identity?.IsAuthenticated == true => LocalRedirect(LocalReturnUrl()),
            AuthModes.Forms => Page(),
            _ => LocalRedirect("/"),
        };
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (auth.Mode != AuthModes.Forms)
        {
            return NotFound();
        }

        if (attempts.Count(HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown") is { } wait)
        {
            var minutes = (int)Math.Ceiling(wait.TotalMinutes);
            Error = $"Too many attempts. Wait {(minutes <= 1 ? "a minute" : $"{minutes} minutes")}, then try again.";
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return Page();
        }

        var userOk = FixedTimeEquals(Username ?? string.Empty, auth.Forms.Username!);
        var hasher = new PasswordHasher<string>();
        var result = hasher.VerifyHashedPassword("winnow", userOk ? auth.Forms.PasswordHash! : DummyHash, Password ?? string.Empty);
        if (!userOk || result == PasswordVerificationResult.Failed)
        {
            Error = GenericError;
            return Page();
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, auth.Forms.Username!)], AuthenticationSetup.CookieScheme);
        await HttpContext.SignInAsync(AuthenticationSetup.CookieScheme, new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
        return LocalRedirect(LocalReturnUrl());
    }

    private string LocalReturnUrl() => !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/";

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
