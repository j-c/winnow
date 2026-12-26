using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

public sealed class RetryPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static Item InProgress()
    {
        var item = Item.Create("item-1", YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ", Now);
        item.Claim("worker-1", Now.AddMinutes(15), Now);
        return item;
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 60)]
    [InlineData(2, 120)]
    [InlineData(-1, 30)]
    public void The_wait_doubles_with_each_attempt(int attemptsMade, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), RetryPolicy.DelayAfter(attemptsMade));

    [Theory]
    [InlineData(FailureCode.NotYetAvailable)]
    [InlineData(FailureCode.YouTubeBlocked)]
    [InlineData(FailureCode.ProviderUnavailable)]
    [InlineData(FailureCode.ProviderInvalidResponse)]
    [InlineData(FailureCode.InternalError)]
    public void Temporary_failures_are_retried_until_the_attempts_run_out(FailureCode code)
    {
        var item = InProgress();

        Assert.True(RetryPolicy.ShouldRetryAutomatically(item, code));
        item.ScheduleAutomaticRetry(Now.AddSeconds(30), Now);
        item.Claim("worker-1", Now.AddMinutes(15), Now.AddSeconds(31));
        Assert.True(RetryPolicy.ShouldRetryAutomatically(item, code));
        item.ScheduleAutomaticRetry(Now.AddSeconds(90), Now);
        item.Claim("worker-1", Now.AddMinutes(15), Now.AddSeconds(91));

        Assert.Equal(Item.MaxAutomaticAttempts - 1, item.Attempts);
        Assert.False(RetryPolicy.ShouldRetryAutomatically(item, code));
    }

    [Theory]
    [InlineData(FailureCode.VideoUnavailable)]
    [InlineData(FailureCode.NoCaptions)]
    [InlineData(FailureCode.InsufficientSpeech)]
    public void Permanent_failures_are_never_retried_by_themselves(FailureCode code) =>
        Assert.False(RetryPolicy.ShouldRetryAutomatically(InProgress(), code));

    [Fact]
    public void A_manual_retry_resets_the_attempts_and_the_failure()
    {
        var item = InProgress();
        item.ScheduleAutomaticRetry(Now.AddSeconds(30), Now);
        item.Claim("worker-1", Now.AddMinutes(15), Now.AddSeconds(31));
        item.Fail(FailureCode.ProviderUnavailable, "down", Now.AddMinutes(1));

        item.Retry(Now.AddMinutes(2));

        Assert.Equal(ItemStatus.Queued, item.Status);
        Assert.Equal(0, item.Attempts);
        Assert.Null(item.FailureCode);
        Assert.Null(item.FailureMessage);
        Assert.False(item.Retryable);
        Assert.Null(item.NextAttemptAt);
    }

    [Theory]
    [InlineData(FailureCode.ProviderUnavailable, true)]
    [InlineData(FailureCode.ProviderInvalidResponse, true)]
    [InlineData(FailureCode.InternalError, true)]
    [InlineData(FailureCode.NoCaptions, false)]
    public void Reprocessing_follows_the_same_rule_and_counts_its_own_tries(FailureCode code, bool again)
    {
        var item = InProgress();
        item.ScheduleAutomaticRetry(Now, Now);
        item.Claim("worker-1", Now, Now);
        item.ScheduleAutomaticRetry(Now, Now);
        item.Claim("worker-1", Now, Now);
        item.BeginSummarising(Now);
        item.Complete(Now);
        item.RequestReprocessing(Now);

        for (var tries = 1; tries < Item.MaxAutomaticAttempts; tries++)
        {
            item.ClaimReprocessing("worker-1", Now, Now);
            Assert.Equal(again, RetryPolicy.ShouldReprocessAgain(item, code));
            item.ReprocessLater(Now, Now);
        }

        Assert.False(RetryPolicy.ShouldReprocessAgain(item, code));
        Assert.Equal((2, 2), (item.Attempts, item.ReprocessAttempts));
    }
}
