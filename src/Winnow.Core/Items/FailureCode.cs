namespace Winnow.Core.Items;

/// <summary>Why an item failed. Wire names are stable (they appear in the API).</summary>
public enum FailureCode
{
    VideoUnavailable,
    NotYetAvailable,
    NoCaptions,
    InsufficientSpeech,
    YouTubeBlocked,
    ProviderUnavailable,
    ProviderInvalidResponse,
    InternalError,
}

public static class FailureCodes
{
    private static readonly Dictionary<FailureCode, (string Wire, bool Retryable)> Table = new()
    {
        [FailureCode.VideoUnavailable] = ("video_unavailable", false),
        [FailureCode.NotYetAvailable] = ("not_yet_available", true),
        [FailureCode.NoCaptions] = ("no_captions", false),
        [FailureCode.InsufficientSpeech] = ("insufficient_speech", false),
        [FailureCode.YouTubeBlocked] = ("youtube_blocked", true),
        [FailureCode.ProviderUnavailable] = ("provider_unavailable", true),
        [FailureCode.ProviderInvalidResponse] = ("provider_invalid_response", true),
        [FailureCode.InternalError] = ("internal_error", true),
    };

    public static string ToWireName(this FailureCode code) => Table[code].Wire;

    /// <summary>Whether the failure is likely temporary (data-model.md failure codes).</summary>
    public static bool IsRetryable(this FailureCode code) => Table[code].Retryable;

    public static FailureCode FromWireName(string wire) =>
        Table.Where(kv => kv.Value.Wire == wire).Select(kv => kv.Key).Cast<FailureCode?>().FirstOrDefault()
        ?? throw new ArgumentException($"Unknown failure code '{wire}'.", nameof(wire));
}
