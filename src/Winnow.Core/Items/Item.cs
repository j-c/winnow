namespace Winnow.Core.Items;

/// <summary>
/// One submitted video. It is also the durable job-queue entry (research R6). All state changes
/// go through the methods below, which enforce the state machine in data-model.md.
/// </summary>
public sealed class Item
{
    /// <summary>Total automatic attempts before a transient failure becomes a visible failure.</summary>
    public const int MaxAutomaticAttempts = 3;

    private const int MaxFailureMessageLength = 500;

    private Item()
    {
    }

    public string Id { get; private set; } = string.Empty;

    public string VideoId { get; private set; } = string.Empty;

    public string SubmittedUrl { get; private set; } = string.Empty;

    public ItemStatus Status { get; private set; }

    public FailureCode? FailureCode { get; private set; }

    public string? FailureMessage { get; private set; }

    public bool Retryable { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public string? LeaseOwner { get; private set; }

    public DateTimeOffset? LeaseExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? Title { get; private set; }

    public string? ChannelName { get; private set; }

    public string? ChannelUrl { get; private set; }

    public int? DurationSeconds { get; private set; }

    public string? ThumbnailUrl { get; private set; }

    public DateOnly? PublishedAt { get; private set; }

    /// <summary>
    /// The item was deleted but its rating is kept, with everything that can calibrate a verdict (003 FR-008). Such an item is only
    /// seen by the code that deals with taste. Written by the repository alone, so that no other update can undo it.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>The owner opened the source from Winnow, or says that they have seen it (003 FR-005). Written by the repository alone.</summary>
    public DateTimeOffset? WatchedAt { get; private set; }

    /// <summary>What kind of source this is. A column when there is a second kind.</summary>
    public string ContentKind => "video";

    /// <summary>Only meaningful for a finished item (003 FR-016).</summary>
    public SuggestionState SuggestionState { get; private set; }

    /// <summary>
    /// Whether the whole gist is being made again (005 FR-019). Like the next three, written by the methods of the repository and the queue for
    /// this alone, so that no other update can undo it.
    /// </summary>
    public ReprocessState ReprocessState { get; private set; }

    /// <summary>Why the latest reprocessing failed. Set only with <see cref="ReprocessState.Failed"/>.</summary>
    public FailureCode? ReprocessFailure { get; private set; }

    /// <summary>Automatic tries of this reprocessing that failed.</summary>
    public int ReprocessAttempts { get; private set; }

    /// <summary>A pending reprocessing is not tried again before this time.</summary>
    public DateTimeOffset? ReprocessAfter { get; private set; }

    /// <summary>A worker holds the item to make its suggestion again.</summary>
    public bool IsMakingSuggestion => Status == ItemStatus.Done && SuggestionState == SuggestionState.Pending && LeaseOwner is not null;

    /// <summary>A worker holds the item to make its whole gist again. A suggestion that was asked for before goes first.</summary>
    public bool IsReprocessing =>
        Status == ItemStatus.Done && ReprocessState == ReprocessState.Pending && SuggestionState != SuggestionState.Pending && LeaseOwner is not null;

    public bool IsInProgress => Status is ItemStatus.FetchingCaptions or ItemStatus.Summarising;

    public bool CanRetryAutomatically => Attempts + 1 < MaxAutomaticAttempts;

    public bool CanReprocessAgain => ReprocessAttempts + 1 < MaxAutomaticAttempts;

    public static Item Create(string id, YouTubeVideoId videoId, string submittedUrl, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(submittedUrl);
        if (videoId.Value is null)
        {
            throw new ArgumentException("A video ID is required.", nameof(videoId));
        }

        return new Item
        {
            Id = id,
            VideoId = videoId.Value,
            SubmittedUrl = submittedUrl,
            Status = ItemStatus.Queued,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Queued (and due) or in progress with an expired lease → fetching captions. Taking over an
    /// expired lease restarts the item from the beginning without counting an attempt.
    /// </summary>
    public void Claim(string owner, DateTimeOffset leaseExpiresAt, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        var claimable = Status switch
        {
            ItemStatus.Queued => NextAttemptAt is null || NextAttemptAt <= now,
            ItemStatus.FetchingCaptions or ItemStatus.Summarising => LeaseExpiresAt is { } expiry && expiry <= now,
            _ => false,
        };
        if (!claimable)
        {
            throw Invalid("claimed");
        }

        Status = ItemStatus.FetchingCaptions;
        LeaseOwner = owner;
        LeaseExpiresAt = leaseExpiresAt;
        NextAttemptAt = null;
        Touch(now);
    }

    /// <summary>The owner is still working: push the lease out. Does not count as a change to the item.</summary>
    public void RenewLease(DateTimeOffset leaseExpiresAt)
    {
        if (!IsInProgress && !IsMakingSuggestion && !IsReprocessing)
        {
            throw Invalid("given a longer lease");
        }

        LeaseExpiresAt = leaseExpiresAt;
    }

    public void SetVideoDetails(VideoDetails details, DateTimeOffset now)
    {
        RequireStatus(ItemStatus.FetchingCaptions, "given video details");
        Title = details.Title;
        ChannelName = details.ChannelName;
        ChannelUrl = details.ChannelUrl;
        DurationSeconds = details.DurationSeconds;
        ThumbnailUrl = details.ThumbnailUrl;
        PublishedAt = details.PublishedAt;
        Touch(now);
    }

    public void BeginSummarising(DateTimeOffset now)
    {
        RequireStatus(ItemStatus.FetchingCaptions, "moved to summarising");
        Status = ItemStatus.Summarising;
        Touch(now);
    }

    /// <param name="hasSuggestion">False when the verdict could not be made: the item is finished all the same, with its whole gist (003 FR-016).</param>
    public void Complete(DateTimeOffset now, bool hasSuggestion = true)
    {
        RequireStatus(ItemStatus.Summarising, "completed");
        Status = ItemStatus.Done;
        SuggestionState = hasSuggestion ? SuggestionState.Ready : SuggestionState.Failed;
        CompletedAt = now;
        ReleaseLease();
        Touch(now);
    }

    /// <summary>The owner wants the verdict made again. Asking once more while it is being made changes nothing.</summary>
    public void RequestSuggestion(DateTimeOffset now)
    {
        RequireStatus(ItemStatus.Done, "given a new suggestion");
        if (SuggestionState == SuggestionState.Pending)
        {
            return;
        }

        SuggestionState = SuggestionState.Pending;
        ReleaseLease();
        Touch(now);
    }

    /// <summary>A worker starts making the pending suggestion, or takes over from one whose lease expired.</summary>
    public void ClaimSuggestion(string owner, DateTimeOffset leaseExpiresAt, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (Status != ItemStatus.Done || SuggestionState != SuggestionState.Pending || LeaseExpiresAt > now)
        {
            throw Invalid("claimed for a new suggestion");
        }

        LeaseOwner = owner;
        LeaseExpiresAt = leaseExpiresAt;
        Touch(now);
    }

    public void FinishSuggestion(bool made, DateTimeOffset now)
    {
        if (!IsMakingSuggestion)
        {
            throw Invalid("finished with a suggestion");
        }

        SuggestionState = made ? SuggestionState.Ready : SuggestionState.Failed;
        ReleaseLease();
        Touch(now);
    }

    /// <summary>The owner wants the whole gist made again. Asking once more while it is being made changes nothing.</summary>
    public void RequestReprocessing(DateTimeOffset now)
    {
        RequireStatus(ItemStatus.Done, "reprocessed");
        if (ReprocessState == ReprocessState.Pending)
        {
            return;
        }

        // The lease stays: it can belong to a suggestion that is being made, which is finished first.
        SetReprocessing(ReprocessState.Pending, null, 0, null, now);
    }

    /// <summary>A worker starts the pending reprocessing, or takes over from one whose lease expired.</summary>
    public void ClaimReprocessing(string owner, DateTimeOffset leaseExpiresAt, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (Status != ItemStatus.Done || ReprocessState != ReprocessState.Pending || SuggestionState == SuggestionState.Pending || LeaseExpiresAt > now || ReprocessAfter > now)
        {
            throw Invalid("claimed for reprocessing");
        }

        LeaseOwner = owner;
        LeaseExpiresAt = leaseExpiresAt;
        Touch(now);
    }

    /// <summary>A temporary failure: it stays pending and waits, counting one try.</summary>
    public void ReprocessLater(DateTimeOffset after, DateTimeOffset now)
    {
        RequireReprocessing("reprocessed later");
        if (!CanReprocessAgain)
        {
            throw Invalid("reprocessed later (attempts exhausted)");
        }

        ReleaseLease();
        SetReprocessing(ReprocessState.Pending, null, ReprocessAttempts + 1, after, now);
    }

    /// <summary>There is no new gist, and the old one stays as it is.</summary>
    public void FailReprocessing(FailureCode code, DateTimeOffset now)
    {
        RequireReprocessing("reprocessed without success");
        ReleaseLease();
        SetReprocessing(ReprocessState.Failed, code, ReprocessAttempts, null, now);
    }

    /// <summary>The new gist, its tags and its suggestion are there. The times of the item stay, and with them its place in the list (005 FR-021).</summary>
    public void FinishReprocessing(DateTimeOffset now)
    {
        RequireReprocessing("reprocessed");
        SuggestionState = SuggestionState.Ready;
        ReleaseLease();
        SetReprocessing(ReprocessState.None, null, 0, null, now);
    }

    private void SetReprocessing(ReprocessState state, FailureCode? failure, int attempts, DateTimeOffset? after, DateTimeOffset now)
    {
        ReprocessState = state;
        ReprocessFailure = failure;
        ReprocessAttempts = attempts;
        ReprocessAfter = after;
        Touch(now);
    }

    public void Fail(FailureCode code, string message, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        RequireInProgress("failed");
        Status = ItemStatus.Failed;
        FailureCode = code;
        FailureMessage = Truncate(message.Trim());
        Retryable = code.IsRetryable();
        ReleaseLease();
        Touch(now);
    }

    /// <summary>A transient failure: back to queued with a backoff, counting one attempt.</summary>
    public void ScheduleAutomaticRetry(DateTimeOffset nextAttemptAt, DateTimeOffset now)
    {
        RequireInProgress("retried automatically");
        if (!CanRetryAutomatically)
        {
            throw Invalid("retried automatically (attempts exhausted)");
        }

        Status = ItemStatus.Queued;
        Attempts++;
        NextAttemptAt = nextAttemptAt;
        ReleaseLease();
        Touch(now);
    }

    /// <summary>The user retries a failed item: back to queued with a clean slate.</summary>
    public void Retry(DateTimeOffset now)
    {
        RequireStatus(ItemStatus.Failed, "retried");
        Status = ItemStatus.Queued;
        Attempts = 0;
        NextAttemptAt = null;
        FailureCode = null;
        FailureMessage = null;
        Retryable = false;
        Touch(now);
    }

    private static string Truncate(string message) =>
        message.Length <= MaxFailureMessageLength ? message : message[..(MaxFailureMessageLength - 1)] + "…";

    private InvalidItemTransitionException Invalid(string action) =>
        new($"Item {Id} in status {Status} cannot be {action}.");

    private void RequireStatus(ItemStatus expected, string action)
    {
        if (Status != expected)
        {
            throw Invalid(action);
        }
    }

    private void RequireReprocessing(string action)
    {
        if (!IsReprocessing)
        {
            throw Invalid(action);
        }
    }

    private void RequireInProgress(string action)
    {
        if (!IsInProgress)
        {
            throw Invalid(action);
        }
    }

    private void ReleaseLease()
    {
        LeaseOwner = null;
        LeaseExpiresAt = null;
    }

    private void Touch(DateTimeOffset now) => UpdatedAt = now;
}
