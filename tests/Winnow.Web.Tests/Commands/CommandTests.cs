using Microsoft.AspNetCore.Identity;
using Winnow.TestSupport;
using Winnow.Web.Commands;
using Winnow.Web.Tests.Auth;

namespace Winnow.Web.Tests.Commands;

public sealed class CommandTests
{
    private static (int Code, string Out, string Err) Run(string[] args, params string?[] passwords)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var queue = new Queue<string?>(passwords);
        var code = CommandLine.Run(args, output, error, _ => queue.Count > 0 ? queue.Dequeue() : null);
        return (code, output.ToString().Trim(), error.ToString().Trim());
    }

    [Fact]
    public void Hash_password_prints_a_hash_the_password_hasher_accepts()
    {
        var (code, hash, _) = Run(["hash-password"], "s3cret pass", "s3cret pass");

        Assert.Equal(0, code);
        var hasher = new PasswordHasher<string>();
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword("winnow", hash, "s3cret pass"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword("winnow", hash, "other"));
    }

    [Fact]
    public async Task A_hash_from_the_command_signs_in_through_forms_mode()
    {
        var (_, hash, _) = Run(["hash-password"], "pw-123", "pw-123");
        using var app = new WinnowAppFactory()
            .WithSetting("Auth:Mode", "forms")
            .WithSetting("Auth:Forms:Username", "owner")
            .WithSetting("Auth:Forms:PasswordHash", hash);
        using var client = app.CreateBrowser();

        var login = await client.LoginAsync(password: "pw-123");

        Assert.NotNull(login.SetCookieFor(AuthTestHelpers.SessionCookie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Hash_password_without_a_password_fails(string? password)
    {
        var (code, output, error) = Run(["hash-password"], password);

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.Contains("No password", error);
    }

    [Fact]
    public void Hash_password_with_a_mismatched_repeat_fails_without_printing_a_hash()
    {
        var (code, output, error) = Run(["hash-password"], "one", "two");

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.Contains("do not match", error);
    }

    [Fact]
    public void Generate_key_prints_a_base64_256_bit_key_the_app_accepts()
    {
        var (code, key, _) = Run(["generate-key"]);

        Assert.Equal(0, code);
        Assert.Equal(32, Convert.FromBase64String(key).Length);
        using var app = AuthTestHelpers.FormsApp().WithSetting("DataProtection:Key", key);
        app.CreateClient();
        Assert.NotEqual(key, Run(["generate-key"]).Out);
    }

    [Fact]
    public void An_unknown_command_is_reported()
    {
        var (code, _, error) = Run(["frobnicate"]);

        Assert.Equal(2, code);
        Assert.Contains("frobnicate", error);
    }

    [Theory]
    [InlineData("hash-password", true)]
    [InlineData("generate-key", true)]
    [InlineData("--urls", false)]
    public void Only_the_two_commands_are_dispatched(string first, bool expected)
    {
        Assert.Equal(expected, CommandLine.IsCommand([first]));
        Assert.False(CommandLine.IsCommand([]));
    }
}
