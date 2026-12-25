using Microsoft.AspNetCore.Identity;

namespace Winnow.TestSupport;

/// <summary>A copy of Winnow that is protected with a username and password.</summary>
public static class FormsCopy
{
    public const string Username = "owner";
    public const string Password = "correct horse battery staple";

    public static string Hash(string password) => new PasswordHasher<string>().HashPassword("winnow", password);

    public static WinnowAppFactory WithFormsSignIn(this WinnowAppFactory app) => app
        .WithSetting("Auth:Mode", "forms")
        .WithSetting("Auth:Forms:Username", Username)
        .WithSetting("Auth:Forms:PasswordHash", Hash(Password))
        .SyncClockWithBrowser();

    /// <summary>
    /// Browsers and the test client's cookie jar use the real clock but the app uses the fake one (January 2026), so a session cookie
    /// would arrive already expired. Put the fake clock at the real time.
    /// </summary>
    public static WinnowAppFactory SyncClockWithBrowser(this WinnowAppFactory app)
    {
        app.Time.SetUtcNow(DateTimeOffset.UtcNow);
        return app;
    }
}
