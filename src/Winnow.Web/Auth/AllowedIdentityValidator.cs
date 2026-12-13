using System.Security.Claims;

namespace Winnow.Web.Auth;

/// <summary>Admits exactly one identity: a given <c>sub</c>, or a given verified <c>email</c> (FR-029).</summary>
public static class AllowedIdentityValidator
{
    public static bool IsAllowed(ClaimsPrincipal principal, string? allowedClaim, string? allowedValue)
    {
        if (string.IsNullOrEmpty(allowedValue))
        {
            return false;
        }

        switch (allowedClaim)
        {
            case "sub":
                return string.Equals(principal.FindFirstValue("sub"), allowedValue, StringComparison.Ordinal);
            case "email":
                return string.Equals(principal.FindFirstValue("email"), allowedValue, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(principal.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
            default:
                return false;
        }
    }
}
