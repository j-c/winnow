using System.Security.Claims;
using Winnow.Web.Auth;

namespace Winnow.Web.Tests.Auth;

/// <summary>Exactly one identity gets in (FR-029): by <c>sub</c>, or by a verified <c>email</c>.</summary>
public sealed class AllowedIdentityValidatorTests
{
    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity([.. claims.Select(c => new Claim(c.Type, c.Value))], "test"));

    [Fact]
    public void The_subject_must_match_exactly()
    {
        Assert.True(AllowedIdentityValidator.IsAllowed(Principal(("sub", "user-1")), "sub", "user-1"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("sub", "USER-1")), "sub", "user-1"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("sub", "user-2")), "sub", "user-1"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(), "sub", "user-1"));
    }

    [Fact]
    public void The_email_must_match_without_regard_to_case_and_be_verified()
    {
        Assert.True(AllowedIdentityValidator.IsAllowed(Principal(("email", "Me@Example.com"), ("email_verified", "true")), "email", "me@example.com"));
        Assert.True(AllowedIdentityValidator.IsAllowed(Principal(("email", "me@example.com"), ("email_verified", "True")), "email", "me@example.com"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("email", "me@example.com"), ("email_verified", "false")), "email", "me@example.com"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("email", "me@example.com")), "email", "me@example.com"));
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("email", "you@example.com"), ("email_verified", "true")), "email", "me@example.com"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void With_no_allowed_value_nobody_gets_in(string? allowed) =>
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("sub", "user-1")), "sub", allowed));

    [Theory]
    [InlineData("name")]
    [InlineData(null)]
    public void An_unsupported_claim_lets_nobody_in(string? claim) =>
        Assert.False(AllowedIdentityValidator.IsAllowed(Principal(("name", "Me"), ("sub", "Me")), claim, "Me"));
}
