using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

public class ItemStateTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly YouTubeVideoId Video = YouTubeVideoId.FromValue("dQw4w9WgXcQ");
    private static readonly VideoDetails Details = new("A title", "A channel", "https://www.youtube.com/@chan", 600, "https://i.ytimg.com/x.jpg", new DateOnly(2026, 1, 2));

    private static Item NewItem() => Item.Create("01JD0000000000000000000001", Video, "https://youtu.be/dQw4w9WgXcQ", T0);

    private static Item InState(ItemStatus status)
    {
        var item = NewItem();
        switch (status)
        {
            case ItemStatus.Queued:
                break;
            case ItemStatus.FetchingCaptions:
                item.Claim("w1", T0.AddMinutes(5), T0);
                break;
            case ItemStatus.Summarising:
                item.Claim("w1", T0.AddMinutes(5), T0);
                item.BeginSummarising(T0);
                break;
            case ItemStatus.Done:
                item.Claim("w1", T0.AddMinutes(5), T0);
                item.BeginSummarising(T0);
                item.Complete(T0);
                break;
            case ItemStatus.Failed:
                item.Claim("w1", T0.AddMinutes(5), T0);
                item.Fail(FailureCode.NoCaptions, "No captions are available for this video.", T0);
                break;
        }

        return item;
    }

    private static void AssertFailureFieldsClear(Item item)
    {
        Assert.Null(item.FailureCode);
        Assert.Null(item.FailureMessage);
        Assert.False(item.Retryable);
    }

    private static void AssertLeaseClear(Item item)
    {
        Assert.Null(item.LeaseOwner);
        Assert.Null(item.LeaseExpiresAt);
    }

    [Fact]
    public void A_new_item_is_queued_with_no_failure_and_no_lease()
    {
        var item = NewItem();

        Assert.Equal("01JD0000000000000000000001", item.Id);
        Assert.Equal("dQw4w9WgXcQ", item.VideoId);
        Assert.Equal("https://youtu.be/dQw4w9WgXcQ", item.SubmittedUrl);
        Assert.Equal(ItemStatus.Queued, item.Status);
        Assert.Equal(0, item.Attempts);
        Assert.Equal(T0, item.CreatedAt);
        Assert.Equal(T0, item.UpdatedAt);
        Assert.Null(item.CompletedAt);
        Assert.Null(item.NextAttemptAt);
        Assert.Null(item.Title);
        AssertFailureFieldsClear(item);
        AssertLeaseClear(item);
    }

    [Fact]
    public void Happy_path_runs_queued_fetching_summarising_done()
    {
        var item = NewItem();

        item.Claim("w1", T0.AddMinutes(5), T0.AddSeconds(1));
        Assert.Equal(ItemStatus.FetchingCaptions, item.Status);
        Assert.Equal("w1", item.LeaseOwner);
        Assert.Equal(T0.AddMinutes(5), item.LeaseExpiresAt);
        Assert.Equal(T0.AddSeconds(1), item.UpdatedAt);

        item.SetVideoDetails(Details, T0.AddSeconds(2));
        item.BeginSummarising(T0.AddSeconds(3));
        Assert.Equal(ItemStatus.Summarising, item.Status);

        item.Complete(T0.AddSeconds(4));
        Assert.Equal(ItemStatus.Done, item.Status);
        Assert.Equal(T0.AddSeconds(4), item.CompletedAt);
        AssertLeaseClear(item);
        AssertFailureFieldsClear(item);
    }

    [Fact]
    public void Video_details_are_stored_on_the_item()
    {
        var item = InState(ItemStatus.FetchingCaptions);

        item.SetVideoDetails(Details, T0.AddSeconds(2));

        Assert.Equal("A title", item.Title);
        Assert.Equal("A channel", item.ChannelName);
        Assert.Equal("https://www.youtube.com/@chan", item.ChannelUrl);
        Assert.Equal(600, item.DurationSeconds);
        Assert.Equal("https://i.ytimg.com/x.jpg", item.ThumbnailUrl);
        Assert.Equal(new DateOnly(2026, 1, 2), item.PublishedAt);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Video_details_can_only_be_set_while_fetching_captions(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).SetVideoDetails(Details, T0));
    }

    [Theory]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Claim_is_only_allowed_from_queued_or_an_expired_lease(ItemStatus status)
    {
        var item = InState(status);

        // Lease (5 min from T0) is still valid at T0 + 1 min.
        Assert.Throws<InvalidItemTransitionException>(() => item.Claim("w2", T0.AddMinutes(10), T0.AddMinutes(1)));
    }

    [Theory]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    public void An_in_progress_item_with_an_expired_lease_can_be_reclaimed(ItemStatus status)
    {
        var item = InState(status);

        item.Claim("w2", T0.AddMinutes(20), T0.AddMinutes(6));

        Assert.Equal(ItemStatus.FetchingCaptions, item.Status);
        Assert.Equal("w2", item.LeaseOwner);
        Assert.Equal(0, item.Attempts);
    }

    [Fact]
    public void A_queued_item_waiting_for_its_backoff_cannot_be_claimed_yet()
    {
        var item = InState(ItemStatus.FetchingCaptions);
        item.ScheduleAutomaticRetry(T0.AddMinutes(10), T0.AddMinutes(1));

        Assert.Throws<InvalidItemTransitionException>(() => item.Claim("w1", T0.AddMinutes(30), T0.AddMinutes(5)));

        item.Claim("w1", T0.AddMinutes(30), T0.AddMinutes(10));
        Assert.Equal(ItemStatus.FetchingCaptions, item.Status);
        Assert.Null(item.NextAttemptAt);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Begin_summarising_only_from_fetching_captions(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).BeginSummarising(T0));
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Complete_only_from_summarising(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).Complete(T0));
    }

    [Theory]
    [InlineData(ItemStatus.FetchingCaptions, FailureCode.NoCaptions)]
    [InlineData(ItemStatus.Summarising, FailureCode.ProviderUnavailable)]
    public void Fail_records_code_message_and_retryability_and_releases_the_lease(ItemStatus from, FailureCode code)
    {
        var item = InState(from);

        item.Fail(code, "Something specific went wrong.", T0.AddSeconds(9));

        Assert.Equal(ItemStatus.Failed, item.Status);
        Assert.Equal(code, item.FailureCode);
        Assert.Equal("Something specific went wrong.", item.FailureMessage);
        Assert.Equal(code.IsRetryable(), item.Retryable);
        Assert.Equal(T0.AddSeconds(9), item.UpdatedAt);
        Assert.Null(item.CompletedAt);
        AssertLeaseClear(item);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Fail_is_not_allowed_outside_processing(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).Fail(FailureCode.InternalError, "x", T0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Fail_requires_a_message(string message)
    {
        Assert.Throws<ArgumentException>(() => InState(ItemStatus.FetchingCaptions).Fail(FailureCode.InternalError, message, T0));
    }

    [Theory]
    [InlineData(FailureCode.VideoUnavailable, "video_unavailable", false)]
    [InlineData(FailureCode.NotYetAvailable, "not_yet_available", true)]
    [InlineData(FailureCode.NoCaptions, "no_captions", false)]
    [InlineData(FailureCode.InsufficientSpeech, "insufficient_speech", false)]
    [InlineData(FailureCode.YouTubeBlocked, "youtube_blocked", true)]
    [InlineData(FailureCode.ProviderUnavailable, "provider_unavailable", true)]
    [InlineData(FailureCode.ProviderInvalidResponse, "provider_invalid_response", true)]
    [InlineData(FailureCode.InternalError, "internal_error", true)]
    public void Failure_codes_have_stable_wire_names_and_the_documented_retryability(FailureCode code, string wire, bool retryable)
    {
        Assert.Equal(wire, code.ToWireName());
        Assert.Equal(retryable, code.IsRetryable());
    }

    [Theory]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    public void A_transient_failure_goes_back_to_queued_with_backoff_and_counts_an_attempt(ItemStatus from)
    {
        var item = InState(from);

        item.ScheduleAutomaticRetry(T0.AddMinutes(2), T0.AddSeconds(30));

        Assert.Equal(ItemStatus.Queued, item.Status);
        Assert.Equal(1, item.Attempts);
        Assert.Equal(T0.AddMinutes(2), item.NextAttemptAt);
        Assert.Equal(T0.AddSeconds(30), item.UpdatedAt);
        AssertFailureFieldsClear(item);
        AssertLeaseClear(item);
    }

    [Fact]
    public void Automatic_retries_stop_after_three_attempts_in_total()
    {
        var item = InState(ItemStatus.FetchingCaptions);
        Assert.True(item.CanRetryAutomatically);

        item.ScheduleAutomaticRetry(T0.AddMinutes(1), T0);
        item.Claim("w1", T0.AddMinutes(9), T0.AddMinutes(1));
        Assert.True(item.CanRetryAutomatically);

        item.ScheduleAutomaticRetry(T0.AddMinutes(2), T0.AddMinutes(1));
        item.Claim("w1", T0.AddMinutes(9), T0.AddMinutes(2));
        Assert.Equal(2, item.Attempts);
        Assert.False(item.CanRetryAutomatically);
        Assert.Throws<InvalidItemTransitionException>(() => item.ScheduleAutomaticRetry(T0.AddMinutes(3), T0.AddMinutes(2)));
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.Done)]
    [InlineData(ItemStatus.Failed)]
    public void Automatic_retry_only_applies_to_in_progress_items(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).ScheduleAutomaticRetry(T0, T0));
    }

    [Fact]
    public void Manual_retry_requeues_a_failed_item_and_clears_the_failure_and_attempts()
    {
        var item = InState(ItemStatus.FetchingCaptions);
        item.ScheduleAutomaticRetry(T0, T0);
        item.Claim("w1", T0.AddMinutes(5), T0);
        item.Fail(FailureCode.YouTubeBlocked, "YouTube refused the request.", T0);

        item.Retry(T0.AddHours(1));

        Assert.Equal(ItemStatus.Queued, item.Status);
        Assert.Equal(0, item.Attempts);
        Assert.Null(item.NextAttemptAt);
        Assert.Equal(T0.AddHours(1), item.UpdatedAt);
        AssertFailureFieldsClear(item);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Done)]
    public void Retry_is_only_allowed_from_failed(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).Retry(T0));
    }

    [Fact]
    public void Done_is_final()
    {
        var item = InState(ItemStatus.Done);

        Assert.Throws<InvalidItemTransitionException>(() => item.Claim("w", T0.AddDays(1), T0.AddDays(1)));
        Assert.Throws<InvalidItemTransitionException>(() => item.Fail(FailureCode.InternalError, "x", T0));
        Assert.Throws<InvalidItemTransitionException>(() => item.ScheduleAutomaticRetry(T0, T0));
        Assert.Throws<InvalidItemTransitionException>(() => item.Retry(T0));
        Assert.Equal(ItemStatus.Done, item.Status);
    }

    [Fact]
    public void Failure_fields_are_set_only_while_failed()
    {
        foreach (var status in Enum.GetValues<ItemStatus>().Where(s => s != ItemStatus.Failed))
        {
            AssertFailureFieldsClear(InState(status));
        }

        Assert.NotNull(InState(ItemStatus.Failed).FailureCode);
    }

    [Fact]
    public void An_item_needs_a_video_id()
    {
        Assert.Throws<ArgumentException>(() => Item.Create("item-1", default, "https://youtu.be/dQw4w9WgXcQ", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void A_lease_can_be_renewed_only_while_the_item_is_in_progress()
    {
        var now = DateTimeOffset.UtcNow;
        var item = Item.Create("item-1", YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ", now);
        Assert.Throws<InvalidItemTransitionException>(() => item.RenewLease(now.AddMinutes(30)));

        item.Claim("worker-1", now.AddMinutes(5), now);
        item.RenewLease(now.AddMinutes(30));

        Assert.Equal(now.AddMinutes(30), item.LeaseExpiresAt);
        Assert.Equal(now, item.UpdatedAt);
    }

    // The suggestion of a finished item (specs/003-owner-taste/data-model.md, "Suggestion state").

    private static Item WithSuggestion(SuggestionState state)
    {
        var item = NewItem();
        item.Claim("w1", T0.AddMinutes(5), T0);
        item.BeginSummarising(T0);
        item.Complete(T0, hasSuggestion: state != SuggestionState.Failed);
        if (state == SuggestionState.Pending)
        {
            item.RequestSuggestion(T0);
        }

        return item;
    }

    [Theory]
    [InlineData(true, SuggestionState.Ready)]
    [InlineData(false, SuggestionState.Failed)]
    public void An_item_is_finished_with_or_without_a_suggestion(bool made, SuggestionState expected)
    {
        var item = InState(ItemStatus.Summarising);

        item.Complete(T0.AddMinutes(1), made);

        Assert.Equal((ItemStatus.Done, expected), (item.Status, item.SuggestionState));
    }

    [Theory]
    [InlineData(SuggestionState.Ready)]
    [InlineData(SuggestionState.Failed)]
    public void A_new_suggestion_can_be_asked_for_claimed_and_finished(SuggestionState before)
    {
        var item = WithSuggestion(before);

        item.RequestSuggestion(T0.AddMinutes(1));
        Assert.Equal(SuggestionState.Pending, item.SuggestionState);
        Assert.False(item.IsMakingSuggestion);

        item.ClaimSuggestion("w2", T0.AddMinutes(10), T0.AddMinutes(2));
        Assert.True(item.IsMakingSuggestion);
        Assert.Equal(ItemStatus.Done, item.Status);
        item.RenewLease(T0.AddMinutes(20));
        Assert.Equal(T0.AddMinutes(20), item.LeaseExpiresAt);

        item.FinishSuggestion(made: true, T0.AddMinutes(3));
        Assert.Equal(SuggestionState.Ready, item.SuggestionState);
        Assert.Null(item.LeaseOwner);
        Assert.Null(item.LeaseExpiresAt);
        Assert.Equal(T0.AddMinutes(3), item.UpdatedAt);
    }

    [Fact]
    public void A_suggestion_that_could_not_be_made_leaves_the_item_finished_and_failed_only_in_that()
    {
        var item = WithSuggestion(SuggestionState.Pending);
        item.ClaimSuggestion("w1", T0.AddMinutes(5), T0);

        item.FinishSuggestion(made: false, T0);

        Assert.Equal((ItemStatus.Done, SuggestionState.Failed), (item.Status, item.SuggestionState));
        Assert.Null(item.FailureCode);
    }

    [Fact]
    public void Asking_again_while_it_is_being_made_changes_nothing()
    {
        var item = WithSuggestion(SuggestionState.Pending);
        item.ClaimSuggestion("w1", T0.AddMinutes(5), T0);

        item.RequestSuggestion(T0.AddMinutes(1));

        Assert.Equal(("w1", T0), (item.LeaseOwner, item.UpdatedAt));
    }

    [Fact]
    public void A_suggestion_can_be_taken_over_only_after_its_lease_expired()
    {
        var item = WithSuggestion(SuggestionState.Pending);
        item.ClaimSuggestion("w1", T0.AddMinutes(5), T0);

        Assert.Throws<InvalidItemTransitionException>(() => item.ClaimSuggestion("w2", T0.AddMinutes(9), T0.AddMinutes(4)));
        item.ClaimSuggestion("w2", T0.AddMinutes(10), T0.AddMinutes(5));

        Assert.Equal("w2", item.LeaseOwner);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Failed)]
    public void Only_a_finished_item_has_a_suggestion_to_make_again(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).RequestSuggestion(T0));
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).ClaimSuggestion("w1", T0.AddMinutes(5), T0));
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).FinishSuggestion(true, T0));
    }

    [Fact]
    public void Nothing_is_claimed_or_finished_that_was_not_asked_for()
    {
        Assert.Throws<InvalidItemTransitionException>(() => WithSuggestion(SuggestionState.Ready).ClaimSuggestion("w1", T0.AddMinutes(5), T0));
        Assert.Throws<InvalidItemTransitionException>(() => WithSuggestion(SuggestionState.Ready).FinishSuggestion(true, T0));
        Assert.Throws<InvalidItemTransitionException>(() => WithSuggestion(SuggestionState.Pending).FinishSuggestion(true, T0));
        Assert.Throws<InvalidItemTransitionException>(() => WithSuggestion(SuggestionState.Pending).RenewLease(T0.AddMinutes(5)));
    }

    // The whole gist of a finished item, made again (specs/005-gist-tags/data-model.md, "Item").

    private static Item Reprocessing(DateTimeOffset? expires = null)
    {
        var item = InState(ItemStatus.Done);
        item.RequestReprocessing(T0);
        item.ClaimReprocessing("w1", expires ?? T0.AddMinutes(5), T0);
        return item;
    }

    private static (ReprocessState, FailureCode?, int, DateTimeOffset?) ReprocessFields(Item item) =>
        (item.ReprocessState, item.ReprocessFailure, item.ReprocessAttempts, item.ReprocessAfter);

    [Fact]
    public void An_item_is_not_reprocessed_until_somebody_asks()
    {
        Assert.Equal((ReprocessState.None, null, 0, null), ReprocessFields(InState(ItemStatus.Done)));
        Assert.False(InState(ItemStatus.Done).IsReprocessing);
    }

    [Theory]
    [InlineData(SuggestionState.Ready)]
    [InlineData(SuggestionState.Failed)]
    public void Reprocessing_is_asked_for_claimed_and_finished_with_a_suggestion_and_without_changing_the_times_of_the_item(SuggestionState before)
    {
        var item = WithSuggestion(before);

        item.RequestReprocessing(T0.AddMinutes(1));
        Assert.Equal((ReprocessState.Pending, null, 0, null), ReprocessFields(item));
        Assert.Equal((ItemStatus.Done, T0.AddMinutes(1)), (item.Status, item.UpdatedAt));
        Assert.False(item.IsReprocessing);

        item.ClaimReprocessing("w2", T0.AddMinutes(10), T0.AddMinutes(2));
        Assert.True(item.IsReprocessing);
        Assert.False(item.IsInProgress || item.IsMakingSuggestion);
        item.RenewLease(T0.AddMinutes(12));
        Assert.Equal(("w2", T0.AddMinutes(12), T0.AddMinutes(2)), (item.LeaseOwner, item.LeaseExpiresAt, item.UpdatedAt));

        item.FinishReprocessing(T0.AddMinutes(3));
        Assert.Equal((ReprocessState.None, null, 0, null), ReprocessFields(item));
        Assert.Equal((ItemStatus.Done, SuggestionState.Ready), (item.Status, item.SuggestionState));
        Assert.Equal((T0, T0, T0.AddMinutes(3)), (item.CreatedAt, item.CompletedAt, item.UpdatedAt));
        AssertLeaseClear(item);
    }

    [Fact]
    public void A_temporary_failure_waits_and_counts_and_the_third_is_the_last()
    {
        var item = Reprocessing();

        item.ReprocessLater(T0.AddSeconds(30), T0);
        Assert.Equal((ReprocessState.Pending, null, 1, T0.AddSeconds(30)), ReprocessFields(item));
        AssertLeaseClear(item);
        Assert.Throws<InvalidItemTransitionException>(() => item.ClaimReprocessing("w1", T0.AddMinutes(5), T0.AddSeconds(29)));

        item.ClaimReprocessing("w1", T0.AddMinutes(5), T0.AddSeconds(30));
        item.ReprocessLater(T0.AddSeconds(90), T0.AddSeconds(30));
        item.ClaimReprocessing("w1", T0.AddMinutes(5), T0.AddSeconds(90));

        Assert.False(item.CanReprocessAgain);
        Assert.Throws<InvalidItemTransitionException>(() => item.ReprocessLater(T0.AddMinutes(5), T0));
        Assert.True(item.IsReprocessing);
    }

    [Fact]
    public void A_failure_is_kept_with_its_code_until_somebody_asks_again()
    {
        var item = Reprocessing();
        item.ReprocessLater(T0.AddSeconds(30), T0);
        item.ClaimReprocessing("w1", T0.AddMinutes(5), T0.AddSeconds(30));

        item.FailReprocessing(FailureCode.ProviderInvalidResponse, T0.AddMinutes(1));

        Assert.Equal((ReprocessState.Failed, FailureCode.ProviderInvalidResponse, 1, null), ReprocessFields(item));
        Assert.Equal((ItemStatus.Done, SuggestionState.Ready, T0.AddMinutes(1)), (item.Status, item.SuggestionState, item.UpdatedAt));
        AssertFailureFieldsClear(item);
        AssertLeaseClear(item);
        Assert.Throws<InvalidItemTransitionException>(() => item.ClaimReprocessing("w1", T0.AddMinutes(9), T0.AddMinutes(2)));

        item.RequestReprocessing(T0.AddMinutes(2));
        Assert.Equal((ReprocessState.Pending, null, 0, null), ReprocessFields(item));
    }

    [Fact]
    public void Asking_again_while_it_is_being_reprocessed_changes_nothing()
    {
        var item = Reprocessing();
        item.ReprocessLater(T0.AddSeconds(30), T0);

        item.RequestReprocessing(T0.AddMinutes(1));

        Assert.Equal((ReprocessState.Pending, null, 1, T0.AddSeconds(30)), ReprocessFields(item));
        Assert.Equal(T0, item.UpdatedAt);
    }

    [Fact]
    public void A_reprocessing_can_be_taken_over_only_after_its_lease_expired()
    {
        var item = Reprocessing(T0.AddMinutes(5));

        Assert.Throws<InvalidItemTransitionException>(() => item.ClaimReprocessing("w2", T0.AddMinutes(9), T0.AddMinutes(4)));
        item.ClaimReprocessing("w2", T0.AddMinutes(10), T0.AddMinutes(5));

        Assert.Equal("w2", item.LeaseOwner);
    }

    [Fact]
    public void A_suggestion_that_is_being_made_keeps_its_worker_and_is_finished_first()
    {
        var item = WithSuggestion(SuggestionState.Pending);
        item.ClaimSuggestion("w1", T0.AddMinutes(5), T0);

        item.RequestReprocessing(T0);

        Assert.Equal(("w1", true, false), (item.LeaseOwner, item.IsMakingSuggestion, item.IsReprocessing));
        Assert.Throws<InvalidItemTransitionException>(() => item.ClaimReprocessing("w2", T0.AddMinutes(9), T0.AddMinutes(6)));
        Assert.Throws<InvalidItemTransitionException>(() => item.FinishReprocessing(T0));

        item.FinishSuggestion(made: true, T0);
        item.ClaimReprocessing("w2", T0.AddMinutes(9), T0);
        Assert.True(item.IsReprocessing);
    }

    [Theory]
    [InlineData(ItemStatus.Queued)]
    [InlineData(ItemStatus.FetchingCaptions)]
    [InlineData(ItemStatus.Summarising)]
    [InlineData(ItemStatus.Failed)]
    public void Only_a_finished_item_has_a_gist_to_make_again(ItemStatus status)
    {
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).RequestReprocessing(T0));
        Assert.Throws<InvalidItemTransitionException>(() => InState(status).ClaimReprocessing("w1", T0.AddMinutes(9), T0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_reprocessing_ends_that_nobody_works_on(bool askedFor)
    {
        var item = InState(ItemStatus.Done);
        if (askedFor)
        {
            item.RequestReprocessing(T0);
        }

        Assert.Throws<InvalidItemTransitionException>(() => item.FinishReprocessing(T0));
        Assert.Throws<InvalidItemTransitionException>(() => item.FailReprocessing(FailureCode.InternalError, T0));
        Assert.Throws<InvalidItemTransitionException>(() => item.ReprocessLater(T0, T0));
        Assert.Throws<InvalidItemTransitionException>(() => item.RenewLease(T0));
    }
}
