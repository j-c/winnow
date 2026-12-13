using Microsoft.Extensions.Options;

namespace Winnow.Infrastructure.Configuration;

/// <summary>YouTube access settings (contracts/configuration.md, "YouTube").</summary>
public sealed class YouTubeOptions
{
    public const string SectionName = "YouTube";

    public string YtDlpPath { get; set; } = "/usr/local/bin/yt-dlp";

    public int TimeoutSeconds { get; set; } = 60;
}

internal sealed class YouTubeOptionsValidator : IValidateOptions<YouTubeOptions>
{
    public ValidateOptionsResult Validate(string? name, YouTubeOptions options)
    {
        List<string> errors = [];
        if (string.IsNullOrWhiteSpace(options.YtDlpPath))
        {
            errors.Add("YouTube:YtDlpPath must not be empty.");
        }

        if (options.TimeoutSeconds < 1)
        {
            errors.Add("YouTube:TimeoutSeconds must be at least 1.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
