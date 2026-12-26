namespace Winnow.Core.Items;

/// <summary>When a failure is retried by itself and how long it waits (FR-008, data-model.md "Item.Attempts").</summary>
public static class RetryPolicy
{
    public static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(30);

    /// <summary>Exponential: 30 s after the first failure, 60 s after the second.</summary>
    public static TimeSpan DelayAfter(int attemptsAlreadyMade) =>
        BaseDelay * Math.Pow(2, Math.Max(attemptsAlreadyMade, 0));

    /// <summary>A temporary failure on an item that still has automatic attempts left.</summary>
    public static bool ShouldRetryAutomatically(Item item, FailureCode code) => code.IsRetryable() && item.CanRetryAutomatically;

    /// <summary>The same rule for a finished item that is reprocessed, whose tries are counted apart (005 research R6).</summary>
    public static bool ShouldReprocessAgain(Item item, FailureCode code) => code.IsRetryable() && item.CanReprocessAgain;
}
