using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace Winnow.Web.Auth;

public static class DataProtectionSetup
{
    public const string KeyName = "DataProtection:Key";

    /// <summary>Where the session key comes from, for the startup log. Never the key itself.</summary>
    public static string Describe(string? secret, string dataDirectory) =>
        string.IsNullOrWhiteSpace(secret)
            ? $"Session key: generated and kept in {Path.Combine(dataDirectory, "keys")}"
            : $"Session key: from the {KeyName} secret";

    /// <summary>Uses the <c>DataProtection:Key</c> secret when set, otherwise a key ring on the data volume (FR-034a).</summary>
    public static IServiceCollection AddWinnowDataProtection(this IServiceCollection services, string? secret, string dataDirectory)
    {
        var protection = services.AddDataProtection().SetApplicationName("winnow");
        if (string.IsNullOrWhiteSpace(secret))
        {
            protection.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")));
            return services;
        }

        var repository = new SecretKeyXmlRepository(ParseKey(secret));
        protection.Services.Configure<KeyManagementOptions>(options =>
        {
            options.AutoGenerateKeys = false;
            options.XmlRepository = repository;
        });
        return services;
    }

    /// <summary>Checks the secret at startup: base64 for exactly 256 bits.</summary>
    public static string? Validate(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return null;
        }

        try
        {
            return ParseKey(secret).Length == 32 ? null : $"{KeyName} must be a base64 256-bit key (see the generate-key command).";
        }
        catch (FormatException)
        {
            return $"{KeyName} must be a base64 256-bit key (see the generate-key command).";
        }
    }

    private static byte[] ParseKey(string secret) => Convert.FromBase64String(secret.Trim());
}
