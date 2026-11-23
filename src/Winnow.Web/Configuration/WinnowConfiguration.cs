namespace Winnow.Web.Configuration;

public static class WinnowConfiguration
{
    public const string DefaultSecretsDirectory = "/run/secrets";

    /// <summary>
    /// Adds secret files as the last configuration layer, so they override appsettings and environment
    /// variables. One file per key; the file name is the key with <c>__</c> for <c>:</c> (research R12).
    /// A missing directory is not an error.
    /// </summary>
    public static IConfigurationBuilder AddWinnowSecrets(this IConfigurationBuilder builder, string? directory = null)
    {
        directory ??= DefaultSecretsDirectory;
        if (Directory.Exists(directory))
        {
            builder.AddKeyPerFile(directory, optional: true);
        }

        return builder;
    }
}
