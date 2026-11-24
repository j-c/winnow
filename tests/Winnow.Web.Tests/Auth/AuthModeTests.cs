using System.Net;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Auth;

public sealed class AuthModeTests
{
    [Fact]
    public void US5_S2_An_unset_mode_refuses_to_start()
    {
        using var app = new WinnowAppFactory().WithoutSetting("Auth:Mode");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:Mode", AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void US5_S2_An_unknown_mode_refuses_to_start()
    {
        using var app = new WinnowAppFactory().WithSetting("Auth:Mode", "basic");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:Mode", AuthTestHelpers.Flatten(ex));
    }

    [Theory]
    [InlineData("Auth:Forms:Username")]
    [InlineData("Auth:Forms:PasswordHash")]
    public void Forms_mode_without_its_settings_refuses_to_start(string missing)
    {
        using var app = AuthTestHelpers.FormsApp().WithoutSetting(missing);

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains(missing, AuthTestHelpers.Flatten(ex));
    }

    [Theory]
    [InlineData("Auth:Oidc:Authority")]
    [InlineData("Auth:Oidc:ClientId")]
    [InlineData("Auth:Oidc:ClientSecret")]
    [InlineData("Auth:Oidc:AllowedClaim")]
    [InlineData("Auth:Oidc:AllowedValue")]
    [InlineData("Winnow:PublicBaseUrl")]
    public void Oidc_mode_without_its_settings_refuses_to_start(string missing)
    {
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", "http://idp.example.internal")
            .WithSetting("Auth:Oidc:ClientId", "winnow")
            .WithSetting("Auth:Oidc:ClientSecret", "s")
            .WithSetting("Auth:Oidc:AllowedClaim", "sub")
            .WithSetting("Auth:Oidc:AllowedValue", "me")
            .WithSetting("Winnow:PublicBaseUrl", "https://winnow.example.com")
            .WithoutSetting(missing);

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains(missing, AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void Oidc_mode_with_an_unsupported_allowed_claim_refuses_to_start()
    {
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", "http://idp.example.internal")
            .WithSetting("Auth:Oidc:ClientId", "winnow")
            .WithSetting("Auth:Oidc:ClientSecret", "s")
            .WithSetting("Auth:Oidc:AllowedClaim", "name")
            .WithSetting("Auth:Oidc:AllowedValue", "me")
            .WithSetting("Winnow:PublicBaseUrl", "https://winnow.example.com");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:Oidc:AllowedClaim", AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void A_non_positive_session_lifetime_refuses_to_start()
    {
        using var app = AuthTestHelpers.FormsApp().WithSetting("Auth:SessionLifetime", "0.00:00:00");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:SessionLifetime", AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void Secret_values_never_appear_in_the_options_text()
    {
        var options = new Winnow.Web.Auth.AuthOptions
        {
            Mode = "oidc",
            Forms = { Username = "owner", PasswordHash = "HASH-SECRET" },
            Oidc = { ClientSecret = "CLIENT-SECRET" },
        };

        var text = options + options.Forms.ToString() + options.Oidc;

        Assert.DoesNotContain("HASH-SECRET", text);
        Assert.DoesNotContain("CLIENT-SECRET", text);
    }

    [Fact]
    public async Task US5_S1_None_mode_logs_a_warning_and_everything_is_open()
    {
        using var app = new WinnowAppFactory().WithSetting("Auth:Mode", "none");
        using var client = app.CreateBrowser();

        var home = await client.GetAsync("/", TestContext.Current.CancellationToken);
        var events = await client.GetAsync("/events", HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Equal(HttpStatusCode.OK, events.StatusCode);
        Assert.Contains(app.Logs.Entries, e => e.StartsWith("Warning", StringComparison.Ordinal) && e.Contains("Auth:Mode is 'none'", StringComparison.Ordinal));
    }

    [Fact]
    public async Task None_mode_has_no_sign_out_button()
    {
        using var app = new WinnowAppFactory();
        using var client = app.CreateClient();

        var html = await client.GetStringAsync("/", TestContext.Current.CancellationToken);

        Assert.DoesNotContain("Sign out", html);
    }

    [Fact]
    public void An_oidc_authority_that_is_not_a_url_refuses_to_start()
    {
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", "not a url")
            .WithSetting("Auth:Oidc:ClientId", "winnow")
            .WithSetting("Auth:Oidc:ClientSecret", "s")
            .WithSetting("Auth:Oidc:AllowedClaim", "sub")
            .WithSetting("Auth:Oidc:AllowedValue", "me")
            .WithSetting("Winnow:PublicBaseUrl", "https://winnow.example.com");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:Oidc:Authority must be an absolute URL", AuthTestHelpers.Flatten(ex));
    }

    [Fact]
    public void An_oidc_callback_path_must_start_with_a_slash()
    {
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "oidc")
            .WithSetting("Auth:Oidc:Authority", "https://idp.example.com")
            .WithSetting("Auth:Oidc:ClientId", "winnow")
            .WithSetting("Auth:Oidc:ClientSecret", "s")
            .WithSetting("Auth:Oidc:AllowedClaim", "sub")
            .WithSetting("Auth:Oidc:AllowedValue", "me")
            .WithSetting("Auth:Oidc:CallbackPath", "signin-oidc")
            .WithSetting("Winnow:PublicBaseUrl", "https://winnow.example.com");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Auth:Oidc:CallbackPath must start with '/'", AuthTestHelpers.Flatten(ex));
    }
}
