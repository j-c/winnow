namespace Winnow.Core.Items;

/// <summary>The plain-language reason shown for each failure code (SC-005). Specific, and says what the person can do.</summary>
public static class FailureMessages
{
    public static string For(FailureCode code) => code switch
    {
        FailureCode.VideoUnavailable => "This video is private, removed or not available where Winnow runs, so it can't be read.",
        FailureCode.NotYetAvailable => "This video hasn't been released yet. Try again once it is out.",
        FailureCode.NoCaptions => "This video has no captions in its own language, so there is nothing to summarise.",
        FailureCode.InsufficientSpeech => "This video has too little speech to summarise.",
        FailureCode.YouTubeBlocked => "YouTube refused the request from this server. Try again later.",
        FailureCode.ProviderUnavailable => "The language model service could not be reached or was too busy. Try again in a few minutes.",
        FailureCode.ProviderInvalidResponse => "The language model answered in a way Winnow couldn't use. Trying again often helps.",
        FailureCode.InternalError => "Something went wrong inside Winnow while processing this video. Trying again often helps.",
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "No message for this failure code."),
    };
}
