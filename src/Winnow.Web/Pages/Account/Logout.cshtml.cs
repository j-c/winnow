using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Winnow.Web.Auth;

namespace Winnow.Web.Pages.Account;

/// <summary><c>POST /logout</c>: ends the session; with OpenID Connect it also asks the provider to end its own (when it can).</summary>
[AllowAnonymous]
public sealed class LogoutModel(AuthOptions auth, IServiceProvider services) : PageModel
{
    public IActionResult OnGet() => LocalRedirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        if (auth.Mode == AuthModes.Oidc)
        {
            if (!await ProviderCanEndSessionAsync())
            {
                await HttpContext.SignOutAsync(AuthenticationSetup.CookieScheme);
                return LocalRedirect(AuthenticationSetup.SignedOutPath);
            }

            return SignOut(
                new AuthenticationProperties { RedirectUri = AuthenticationSetup.SignedOutPath },
                AuthenticationSetup.CookieScheme,
                AuthenticationSetup.OidcScheme);
        }

        if (auth.Mode == AuthModes.Forms)
        {
            await HttpContext.SignOutAsync(AuthenticationSetup.CookieScheme);
            return LocalRedirect(AuthenticationSetup.SignedOutPath);
        }

        return LocalRedirect("/");
    }

    /// <summary>The OpenID Connect handler throws when the provider has no end-session endpoint, so ask first.</summary>
    private async Task<bool> ProviderCanEndSessionAsync()
    {
        try
        {
            var options = services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(AuthenticationSetup.OidcScheme);
            var configuration = await options.ConfigurationManager!.GetConfigurationAsync(HttpContext.RequestAborted);
            return !string.IsNullOrEmpty(configuration.EndSessionEndpoint);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
