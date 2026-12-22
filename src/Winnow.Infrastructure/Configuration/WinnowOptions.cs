using Microsoft.Extensions.Options;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Configuration;

/// <summary>General settings (contracts/configuration.md, "General").</summary>
public sealed class WinnowOptions
{
    public const string SectionName = "Winnow";

    /// <summary>External address of the app; used for redirects, callbacks and Secure cookies.</summary>
    public string? PublicBaseUrl { get; set; }

    public string DataDirectory { get; set; } = "/data";

    /// <summary>BCP-47 language every gist is written in (FR-012c).</summary>
    public string GistLanguage { get; set; } = "en";

    public int Workers { get; set; } = 2;

    /// <summary>How far a key point's timestamp may be moved to land on a caption (research R5).</summary>
    public int TimestampToleranceSeconds { get; set; } = 15;

    /// <summary>Keep-alive interval on the live status stream (research R8).</summary>
    public int EventHeartbeatSeconds { get; set; } = 15;

    /// <summary>Fewer spoken words than this means "too little speech to summarise".</summary>
    public int MinimumSpokenWords { get; set; } = 20;

    /// <summary>The most ratings a verdict is given (003 FR-019).</summary>
    public int RatingLimit { get; set; } = SuggestionSettings.DefaultRatingLimit;

    /// <summary>How long a worker owns an item before another may take it over.</summary>
    public int LeaseMinutes { get; set; } = 15;
}

internal sealed class WinnowOptionsValidator : IValidateOptions<WinnowOptions>
{
    public ValidateOptionsResult Validate(string? name, WinnowOptions options)
    {
        List<string> errors = [];
        if (string.IsNullOrWhiteSpace(options.DataDirectory))
        {
            errors.Add("Winnow:DataDirectory must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(options.GistLanguage))
        {
            errors.Add("Winnow:GistLanguage must not be empty.");
        }

        if (options.Workers < 1)
        {
            errors.Add("Winnow:Workers must be at least 1.");
        }

        if (options.TimestampToleranceSeconds < 0)
        {
            errors.Add("Winnow:TimestampToleranceSeconds must not be negative.");
        }

        if (options.EventHeartbeatSeconds < 1)
        {
            errors.Add("Winnow:EventHeartbeatSeconds must be at least 1.");
        }

        if (options.MinimumSpokenWords < 0)
        {
            errors.Add("Winnow:MinimumSpokenWords must not be negative.");
        }

        if (options.RatingLimit is < 1 or > 100)
        {
            errors.Add("Winnow:RatingLimit must be between 1 and 100.");
        }

        if (options.LeaseMinutes < 1)
        {
            errors.Add("Winnow:LeaseMinutes must be at least 1.");
        }

        if (options.PublicBaseUrl is { Length: > 0 } url && !Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            errors.Add("Winnow:PublicBaseUrl must be an absolute URL such as https://winnow.example.com.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
