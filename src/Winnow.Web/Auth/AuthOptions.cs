namespace Winnow.Web.Auth;

public static class AuthModes
{
    public const string None = "none";
    public const string Forms = "forms";
    public const string Oidc = "oidc";
}

/// <summary>Authentication settings (contracts/configuration.md, "Authentication"). There is no default mode (FR-026).</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string? Mode { get; set; }

    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromDays(30);

    public FormsAuthOptions Forms { get; set; } = new();

    public OidcAuthOptions Oidc { get; set; } = new();

    public override string ToString() => $"AuthOptions {{ Mode = {Mode}, SessionLifetime = {SessionLifetime} }}";
}

public sealed class FormsAuthOptions
{
    public string? Username { get; set; }

    /// <summary>Secret: an ASP.NET Core Identity password hash.</summary>
    public string? PasswordHash { get; set; }

    public override string ToString() => $"FormsAuthOptions {{ Username = {Username}, PasswordHash = *** }}";
}

public sealed class OidcAuthOptions
{
    public string? Authority { get; set; }

    public string? ClientId { get; set; }

    /// <summary>Secret.</summary>
    public string? ClientSecret { get; set; }

    public string Scopes { get; set; } = "openid profile email";

    public string? AllowedClaim { get; set; }

    public string? AllowedValue { get; set; }

    public string CallbackPath { get; set; } = "/signin-oidc";

    public override string ToString() =>
        $"OidcAuthOptions {{ Authority = {Authority}, ClientId = {ClientId}, ClientSecret = ***, AllowedClaim = {AllowedClaim} }}";
}

/// <summary>Checks the auth settings at startup; every message names the key to fix.</summary>
public static class AuthOptionsValidator
{
    public static IReadOnlyList<string> Validate(AuthOptions options, string? publicBaseUrl)
    {
        List<string> errors = [];
        switch (options.Mode)
        {
            case AuthModes.None:
                break;
            case AuthModes.Forms:
                Require(errors, "Auth:Forms:Username", options.Forms.Username);
                Require(errors, "Auth:Forms:PasswordHash", options.Forms.PasswordHash);
                break;
            case AuthModes.Oidc:
                Require(errors, "Auth:Oidc:Authority", options.Oidc.Authority);
                if (!string.IsNullOrWhiteSpace(options.Oidc.Authority) && !Uri.TryCreate(options.Oidc.Authority, UriKind.Absolute, out _))
                {
                    errors.Add("Auth:Oidc:Authority must be an absolute URL.");
                }

                Require(errors, "Auth:Oidc:ClientId", options.Oidc.ClientId);
                Require(errors, "Auth:Oidc:ClientSecret", options.Oidc.ClientSecret);
                Require(errors, "Auth:Oidc:AllowedValue", options.Oidc.AllowedValue);
                if (options.Oidc.AllowedClaim is not ("sub" or "email"))
                {
                    errors.Add("Auth:Oidc:AllowedClaim must be 'sub' or 'email'.");
                }

                if (!options.Oidc.CallbackPath.StartsWith('/'))
                {
                    errors.Add("Auth:Oidc:CallbackPath must start with '/'.");
                }

                Require(errors, "Winnow:PublicBaseUrl (needed for the OpenID callback)", publicBaseUrl);
                break;
            default:
                errors.Add("Auth:Mode must be set to 'none', 'forms' or 'oidc' (there is no default).");
                break;
        }

        if (options.SessionLifetime <= TimeSpan.Zero)
        {
            errors.Add("Auth:SessionLifetime must be positive.");
        }

        return errors;
    }

    private static void Require(List<string> errors, string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{key} is required for this Auth:Mode.");
        }
    }
}
