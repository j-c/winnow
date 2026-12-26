using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Ids;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

public sealed class ItemProcessorTests
{
    private const string VideoId = "dQw4w9WgXcQ";
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 2_000);
    }

    private sealed class Harness
    {
        public InMemoryItemRepository Items { get; } = new();

        public InMemoryTasteRepository Taste { get; } = new();

        public ProcessingSignal Signal { get; } = new();

        public SuggestionService Suggestions { get; private set; } = null!;

        public FakeCaptionSource Captions { get; } = new();

        public FakeLlmClient Llm { get; } = new();

        public List<(string Id, ItemStatus Status)> Published { get; } = [];

        public Item Item { get; private set; } = null!;

        public ItemProcessor Processor { get; private set; } = null!;

        /// <summary>Processes, and while the item waits for an automatic retry, claims it again as if the backoff had passed.</summary>
        public async Task ProcessToEndAsync()
        {
            for (var i = 0; i <= Core.Items.Item.MaxAutomaticAttempts; i++)
            {
                await Processor.ProcessAsync(Item, TestContext.Current.CancellationToken);
                if (Item.Status != ItemStatus.Queued)
                {
                    return;
                }

                Item.Claim("worker-1", Now.AddHours(2), Now.AddHours(1));
            }
        }

        /// <param name="tagClock">Makes the tag step wait and give up as in the app, on this clock.</param>
        public static async Task<Harness> CreateAsync(int minimumSpokenWords = 20, TimeProvider? tagClock = null)
        {
            var h = new Harness();
            h.Item = Item.Create("item-1", YouTubeVideoId.FromValue(VideoId), "https://youtu.be/" + VideoId + "?si=secret", Now);
            await h.Items.AddAsync(h.Item, CancellationToken.None);
            h.Item.Claim("worker-1", Now.AddMinutes(15), Now);
            var events = new Events(h.Item, h.Published);
            var pipeline = new GistPipeline(h.Llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), new FixedTime(), NullLogger<GistPipeline>.Instance);
            var suggestions = new SuggestionService(
                h.Items, h.Taste, new AdditionsWriter(h.Llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), NullLogger<AdditionsWriter>.Instance),
                new VerdictMaker(h.Llm, new Catalog()), new TasteDescriptionService(h.Taste, new FixedTime()), new UlidGenerator(new FixedTime()), h.Signal, events,
                new SuggestionSettings([TimeSpan.Zero, TimeSpan.Zero]), new FixedTime(), NullLogger<SuggestionService>.Instance);
            h.Suggestions = suggestions;
            var tags = new TagService(
                h.Items, new TagMaker(h.Llm, new Catalog()), new TagSettings(tagClock is null ? [TimeSpan.Zero, TimeSpan.Zero] : ProviderRetry.DefaultDelays),
                tagClock ?? new FixedTime(), NullLogger<TagService>.Instance);
            var reprocessor = new Reprocessor(h.Items, h.Taste, pipeline, suggestions, tags, events, new FixedTime(), NullLogger<Reprocessor>.Instance);
            h.Processor = new ItemProcessor(h.Items, h.Captions, pipeline, suggestions, tags, reprocessor, h.Taste, events, new ItemProcessorSettings(minimumSpokenWords), new FixedTime(), NullLogger<ItemProcessor>.Instance);
            return h;
        }
    }

    /// <summary>Counts how often workers would have been woken.</summary>
    private sealed class ProcessingSignal : IProcessingSignal
    {
        public long Version { get; private set; }

        public void Raise() => Version++;

        public Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class Events(Item item, List<(string, ItemStatus)> log) : IItemEvents
    {
        public void Publish(ItemChange change) => log.Add((change.ItemId, item.Status));

        public IItemSubscription Subscribe() => throw new NotSupportedException();
    }

    private static readonly VideoDetails Details = new("A Talk", "A Channel", "https://example.com/c", 600, "https://example.com/t.jpg", new DateOnly(2025, 5, 1));

    private static CaptionContent Content(int words = 120, TranscriptKind kind = TranscriptKind.Human) =>
        new(Details, "en", kind, [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, i * words / 60 < words ? string.Join(' ', Enumerable.Repeat("word", Math.Max(1, words / 60))) : "x"))]);

    private static GistOutput GoodGist() =>
        new("Summary.", [new KeyPointOutput("a", 0, null), new KeyPointOutput("b", 200, null), new KeyPointOutput("c", 400, null)], "Everyone.", [new AdditionOutput(100, "an aside", "filler")]);

    [Fact]
    public async Task A_captioned_video_goes_from_fetching_to_done_with_transcript_and_gist_saved()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Success(Content()));
        h.Llm.Returns(GoodGist());

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(ItemStatus.Done, h.Item.Status);
        Assert.Equal(Now, h.Item.CompletedAt);
        Assert.Equal("A Talk", h.Item.Title);
        Assert.Equal("A Channel", h.Item.ChannelName);
        Assert.Equal(600, h.Item.DurationSeconds);
        var transcript = await h.Items.GetTranscriptAsync("item-1", TestContext.Current.CancellationToken);
        Assert.Equal(60, transcript!.Segments.Count);
        Assert.Equal(TranscriptKind.Human, transcript.Kind);
        var gist = await h.Items.GetGistAsync("item-1", TestContext.Current.CancellationToken);
        Assert.Equal("Summary.", gist!.Tldr);
        Assert.Null(h.Item.FailureCode);
    }

    [Fact]
    public async Task Every_committed_change_is_published_in_order()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Success(Content()));
        h.Llm.Returns(GoodGist());

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.All(h.Published, p => Assert.Equal("item-1", p.Id));
        Assert.Equal(
            [ItemStatus.FetchingCaptions, ItemStatus.FetchingCaptions, ItemStatus.Summarising, ItemStatus.Done],
            h.Published.Select(p => p.Status));
    }

    [Theory]
    [InlineData(FailureCode.VideoUnavailable)]
    [InlineData(FailureCode.NotYetAvailable)]
    [InlineData(FailureCode.NoCaptions)]
    [InlineData(FailureCode.YouTubeBlocked)]
    [InlineData(FailureCode.InternalError)]
    public async Task A_caption_failure_fails_the_item_with_that_code_and_never_calls_the_model(FailureCode code)
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Failed(code, "because reasons"));

        await h.ProcessToEndAsync();

        Assert.Equal(ItemStatus.Failed, h.Item.Status);
        Assert.Equal(code, h.Item.FailureCode);
        Assert.Equal("because reasons", h.Item.FailureMessage);
        Assert.Equal(code.IsRetryable(), h.Item.Retryable);
        Assert.Empty(h.Llm.Requests);
        Assert.Null(await h.Items.GetGistAsync("item-1", TestContext.Current.CancellationToken));
        Assert.Equal(ItemStatus.Failed, h.Published[^1].Status);
    }

    [Fact]
    public async Task Too_little_speech_fails_without_a_model_call_even_when_there_are_many_sound_tags()
    {
        var h = await Harness.CreateAsync();
        var segments = Enumerable.Range(0, 40).Select(i => new TranscriptSegment(i * 5, 5, i % 2 == 0 ? "[Music]" : "♪ [Applause] ♪")).ToList();
        segments.Add(new TranscriptSegment(250, 5, "oh well"));
        h.Captions.For(VideoId, CaptionResult.Success(new CaptionContent(Details, "en", TranscriptKind.AutoGenerated, segments)));

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(FailureCode.InsufficientSpeech, h.Item.FailureCode);
        Assert.False(h.Item.Retryable);
        Assert.Empty(h.Llm.Requests);
        Assert.Equal("A Talk", h.Item.Title);
    }

    [Theory]
    [InlineData(19, ItemStatus.Failed)]
    [InlineData(20, ItemStatus.Done)]
    public async Task The_minimum_spoken_word_count_is_inclusive(int words, ItemStatus expected)
    {
        var h = await Harness.CreateAsync(minimumSpokenWords: 20);
        List<TranscriptSegment> segments = [new(0, 5, string.Join(' ', Enumerable.Repeat("w", words - 2))), new(200, 5, "w w"), new(400, 5, "[Music]")];
        h.Captions.For(VideoId, CaptionResult.Success(new CaptionContent(Details, "en", TranscriptKind.Human, segments)));
        h.Llm.Returns(GoodGist());

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(expected, h.Item.Status);
    }

    [Fact]
    public async Task Only_captions_and_video_details_are_sent_to_the_model()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Success(Content()));
        h.Llm.Returns(GoodGist());

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        var request = Assert.Single(h.Llm.Requests, r => r.Task == "gist");
        var sent = request.SystemPrompt + request.UserContent;
        Assert.Contains("A Talk", sent);
        Assert.Contains("A Channel", sent);
        Assert.Contains("[0] word", sent);
        Assert.DoesNotContain("secret", sent);
        Assert.DoesNotContain("youtu.be", sent);
        Assert.DoesNotContain("https://example.com", sent);
        Assert.DoesNotContain(VideoId, sent);
        Assert.Equal("item-1", request.ItemId);
    }

    [Fact]
    public async Task A_pipeline_failure_fails_the_item_but_keeps_the_transcript()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Success(Content()));
        h.Llm.Fails(LlmErrorKind.Unavailable, "provider down").Fails(LlmErrorKind.Unavailable, "provider down").Fails(LlmErrorKind.Unavailable, "provider down");

        await h.ProcessToEndAsync();

        Assert.Equal(ItemStatus.Failed, h.Item.Status);
        Assert.Equal(FailureCode.ProviderUnavailable, h.Item.FailureCode);
        Assert.True(h.Item.Retryable);
        Assert.NotNull(await h.Items.GetTranscriptAsync("item-1", TestContext.Current.CancellationToken));
        Assert.Null(await h.Items.GetGistAsync("item-1", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unexpected_exception_fails_the_item_without_leaking_its_text()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, () => throw new InvalidOperationException("db password is hunter2"));

        await h.ProcessToEndAsync();

        Assert.Equal(FailureCode.InternalError, h.Item.FailureCode);
        Assert.DoesNotContain("hunter2", h.Item.FailureMessage);
    }

    [Fact]
    public async Task Cancellation_propagates_and_leaves_the_item_in_progress()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, () => throw new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken));

        Assert.Equal(ItemStatus.FetchingCaptions, h.Item.Status);
    }

    [Fact]
    public async Task A_temporary_failure_is_retried_by_itself_with_a_growing_wait_and_then_shown_as_failed()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Failed(FailureCode.YouTubeBlocked, "blocked"));

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);
        Assert.Equal(ItemStatus.Queued, h.Item.Status);
        Assert.Equal(1, h.Item.Attempts);
        Assert.Equal(Now + TimeSpan.FromSeconds(30), h.Item.NextAttemptAt);
        Assert.Null(h.Item.FailureCode);

        h.Item.Claim("worker-1", Now.AddHours(2), Now.AddHours(1));
        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);
        Assert.Equal(ItemStatus.Queued, h.Item.Status);
        Assert.Equal(2, h.Item.Attempts);
        Assert.Equal(Now + TimeSpan.FromSeconds(60), h.Item.NextAttemptAt);

        h.Item.Claim("worker-1", Now.AddHours(2), Now.AddHours(1));
        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);
        Assert.Equal(ItemStatus.Failed, h.Item.Status);
        Assert.True(h.Item.Retryable);
        Assert.Equal(FailureCode.YouTubeBlocked, h.Item.FailureCode);
    }

    [Fact]
    public async Task A_permanent_failure_is_shown_at_once_without_retrying()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Failed(FailureCode.NoCaptions, "none"));

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(ItemStatus.Failed, h.Item.Status);
        Assert.Equal(0, h.Item.Attempts);
        Assert.False(h.Item.Retryable);
    }

    [Fact]
    public async Task A_failed_video_keeps_the_details_that_are_known()
    {
        var h = await Harness.CreateAsync();
        var details = new VideoDetails("Music to relax to", "A channel", "https://www.youtube.com/@channel", 600, "https://i.ytimg.com/x.jpg", null);
        h.Captions.For(VideoId, CaptionResult.Failed(FailureCode.NoCaptions, "none") with { FailedVideo = details });

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(ItemStatus.Failed, h.Item.Status);
        Assert.Equal("Music to relax to", h.Item.Title);
        Assert.Equal("A channel", h.Item.ChannelName);
        Assert.Equal(600, h.Item.DurationSeconds);
    }

    [Fact]
    public async Task A_failure_without_a_message_gets_the_standard_one()
    {
        var h = await Harness.CreateAsync();
        h.Captions.For(VideoId, CaptionResult.Failed(FailureCode.NoCaptions, " "));

        await h.Processor.ProcessAsync(h.Item, TestContext.Current.CancellationToken);

        Assert.Equal(FailureMessages.For(FailureCode.NoCaptions), h.Item.FailureMessage);
    }

    // The suggestion, a step of its own after the gist (spec 003).

    private static async Task<Harness> ReadyToProcessAsync(TimeProvider? tagClock = null)
    {
        var h = await Harness.CreateAsync(tagClock: tagClock);
        h.Captions.For(VideoId, CaptionResult.Success(Content()));
        h.Llm.Returns(GoodGist());
        return h;
    }

    /// <summary>A finished item whose gist is from before spec 003: no additions, and no captions unless asked for.</summary>
    private static async Task<Harness> OlderGistAsync(bool withCaptions = true)
    {
        var h = await Harness.CreateAsync();
        h.Item.SetVideoDetails(Details, Now);
        h.Item.BeginSummarising(Now);
        h.Item.Complete(Now);
        await h.Items.SaveGistAsync(
            Gist.Create("item-1", "en", "Old.", "Everyone.", [new("a", 0, null), new("b", 200, null), new("c", 400, null)], [], null, "p", "m", Now, 600), Ct);
        if (withCaptions)
        {
            await h.Items.SaveTranscriptAsync(Transcript.Create("item-1", "en", TranscriptKind.Human, Content().Segments), Ct);
        }

        Assert.Equal(SuggestAgainOutcome.Requested, await h.Suggestions.RequestAsync("item-1", Ct));
        h.Item.ClaimSuggestion("worker-1", Now.AddMinutes(5), Now);
        return h;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_suggestion_is_made_after_the_gist_and_stored_with_what_it_was_based_on()
    {
        var h = await ReadyToProcessAsync();
        h.Llm.ReturnsVerdict("skip", "Little to gain.", closeCall: true);

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Ready), (h.Item.Status, h.Item.SuggestionState));
        var suggestion = Assert.Single(h.Taste.Suggestions);
        Assert.Equal(("item-1", Verdict.Skip, "Little to gain.", true), (suggestion.ItemId, suggestion.Verdict, suggestion.Reason, suggestion.CloseCall));
        Assert.Equal(TasteText.Default, (await h.Taste.GetTasteTextAsync(suggestion.TasteHash!, Ct))!.Text);
        Assert.Equal(["gist", "verdict", "tags"], h.Llm.Requests.Select(r => r.Task));
    }

    [Fact]
    public async Task A_kept_rating_is_taken_over_only_when_the_new_gist_is_there_and_also_without_a_suggestion()
    {
        var failing = await Harness.CreateAsync();
        failing.Captions.For(VideoId, CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        await failing.Processor.ProcessAsync(failing.Item, Ct);
        Assert.Empty(failing.Taste.Adopted);

        var h = await ReadyToProcessAsync();
        h.Llm.FailsVerdict(LlmErrorKind.InvalidOutput);
        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal([("item-1", VideoId)], h.Taste.Adopted);
        Assert.Equal(SuggestionState.Failed, h.Item.SuggestionState);
    }

    [Fact]
    public async Task The_gist_step_is_not_told_what_is_worth_anybodys_time_and_the_verdict_step_does_not_see_the_captions()
    {
        var h = await ReadyToProcessAsync();

        await h.Processor.ProcessAsync(h.Item, Ct);

        var gist = h.Llm.Requests.Single(r => r.Task == "gist");
        var verdict = h.Llm.Requests.Single(r => r.Task == "verdict");
        Assert.DoesNotContain(TasteText.Default[..60], gist.SystemPrompt + gist.UserContent);
        Assert.Contains(TasteText.Default[..60], verdict.SystemPrompt);
        Assert.DoesNotContain("word word", verdict.SystemPrompt + verdict.UserContent);
        Assert.DoesNotContain("A Talk", verdict.SystemPrompt + verdict.UserContent);
        Assert.DoesNotContain("A Channel", verdict.SystemPrompt + verdict.UserContent);
    }

    [Theory]
    [InlineData(LlmErrorKind.InvalidOutput, 1)]
    [InlineData(LlmErrorKind.Unavailable, 3)]
    public async Task Without_a_verdict_the_item_is_finished_with_its_whole_gist(LlmErrorKind kind, int calls)
    {
        var h = await ReadyToProcessAsync();
        h.Llm.FailsVerdict(kind, times: 3);

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Failed), (h.Item.Status, h.Item.SuggestionState));
        Assert.Null(h.Item.FailureCode);
        Assert.NotNull(await h.Items.GetGistAsync("item-1", Ct));
        Assert.Empty(h.Taste.Suggestions);
        Assert.Equal(calls, h.Llm.Requests.Count(r => r.Task == "verdict"));
    }

    [Fact]
    public async Task A_temporary_provider_error_is_tried_again()
    {
        var h = await ReadyToProcessAsync();
        h.Llm.FailsVerdict(LlmErrorKind.Unavailable, times: 2).ReturnsVerdict("watch");

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal(SuggestionState.Ready, h.Item.SuggestionState);
        Assert.Equal(3, h.Llm.Requests.Count(r => r.Task == "verdict"));
    }

    [Fact]
    public async Task An_unexpected_error_in_the_verdict_step_does_not_fail_the_item()
    {
        var h = await ReadyToProcessAsync();
        h.Taste.Failure = new InvalidOperationException("the database is down");

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Failed), (h.Item.Status, h.Item.SuggestionState));
    }

    [Fact]
    public async Task An_item_interrupted_after_its_gist_was_stored_goes_on_with_the_suggestion()
    {
        var h = await Harness.CreateAsync();
        await h.Items.SaveGistAsync(
            Gist.Create("item-1", "en", "Stored.", "Everyone.", [new("a", 0, null), new("b", 200, null), new("c", 400, null)], [], [], "p", "m", Now, 600), Ct);

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Ready), (h.Item.Status, h.Item.SuggestionState));
        Assert.Equal(["verdict", "tags"], h.Llm.Requests.Select(r => r.Task));
        Assert.Equal([ItemStatus.FetchingCaptions, ItemStatus.Summarising, ItemStatus.Done], h.Published.Select(p => p.Status));
    }

    [Fact]
    public async Task Suggesting_again_for_an_older_gist_writes_its_additions_first_and_leaves_the_rest_of_it_alone()
    {
        var h = await OlderGistAsync();
        h.Llm.Returns(new AdditionsOutput([new(300, "a worked example", "substance")])).ReturnsVerdict("skim", jumpTo: "A1");

        await h.Processor.SuggestAgainAsync(h.Item, Ct);

        Assert.Equal(["additions", "verdict"], h.Llm.Requests.Select(r => r.Task));
        var gist = await h.Items.GetGistAsync("item-1", Ct);
        Assert.Equal("a worked example", Assert.Single(gist!.Additions!).What);
        Assert.Equal(("Old.", 3), (gist.Tldr, gist.KeyPoints.Count));
        Assert.Equal([new JumpMark(JumpTarget.Addition, 1)], Assert.Single(h.Taste.Suggestions).JumpTo);
        Assert.Equal((SuggestionState.Ready, null), (h.Item.SuggestionState, h.Item.LeaseOwner));
    }

    [Fact]
    public async Task Without_additions_or_captions_to_make_them_from_an_older_gist_gets_no_new_suggestion()
    {
        var failing = await OlderGistAsync();
        failing.Llm.Fails(LlmErrorKind.InvalidOutput);
        await failing.Processor.SuggestAgainAsync(failing.Item, Ct);

        var bare = await OlderGistAsync(withCaptions: false);
        await bare.Processor.SuggestAgainAsync(bare.Item, Ct);

        Assert.Equal((SuggestionState.Failed, SuggestionState.Failed), (failing.Item.SuggestionState, bare.Item.SuggestionState));
        Assert.Empty(bare.Llm.Requests);
        Assert.Null((await failing.Items.GetGistAsync("item-1", Ct))!.Additions);
    }

    [Fact]
    public async Task A_suggestion_for_an_item_that_was_deleted_meanwhile_is_dropped()
    {
        var h = await OlderGistAsync();
        await h.Items.DeleteAsync("item-1", Ct);

        await h.Processor.SuggestAgainAsync(h.Item, Ct);

        Assert.Empty(h.Taste.Suggestions);
        Assert.Equal(SuggestionState.Pending, h.Item.SuggestionState);
    }

    [Fact]
    public async Task Storing_a_suggestion_for_a_deleted_item_fails_quietly()
    {
        var h = await OlderGistAsync();
        h.Llm.Returns<AdditionsOutput>(_ =>
        {
            h.Items.DeleteAsync("item-1", Ct).Wait(Ct);
            throw new InvalidOperationException("no such item");
        });

        Assert.False(await h.Suggestions.MakeAsync(h.Item, Ct));
    }

    [Fact]
    public async Task A_new_suggestion_can_be_asked_for_only_once_at_a_time_and_only_for_a_finished_item()
    {
        var h = await ReadyToProcessAsync();
        Assert.Equal(SuggestAgainOutcome.NotFound, await h.Suggestions.RequestAsync("nope", Ct));
        Assert.Equal(SuggestAgainOutcome.NotFinished, await h.Suggestions.RequestAsync("item-1", Ct));
        await h.Processor.ProcessAsync(h.Item, Ct);
        h.Published.Clear();

        Assert.Equal(SuggestAgainOutcome.Requested, await h.Suggestions.RequestAsync("item-1", Ct));
        Assert.Equal(SuggestAgainOutcome.Requested, await h.Suggestions.RequestAsync("item-1", Ct));

        Assert.Equal(SuggestionState.Pending, h.Item.SuggestionState);
        Assert.Equal(1, h.Signal.Version);
        Assert.Single(h.Published);
    }

    [Fact]
    public async Task A_suggestion_uses_the_owners_description_and_ratings_and_records_both()
    {
        var h = await ReadyToProcessAsync();
        await h.Taste.SaveDescriptionAsync(TasteDescription.Create("Only proofs.", TasteText.Default, Now), Ct);
        h.Taste.Rated.AddRange([RatedItems.Rated("older", day: 1), RatedItems.Rated("newer", day: 2), RatedItems.Rated("item-1", day: 3)]);

        await h.Processor.ProcessAsync(h.Item, Ct);

        var suggestion = Assert.Single(h.Taste.Suggestions);
        Assert.Equal(["r-newer", "r-older"], suggestion.RatingIds);
        var text = await h.Taste.GetTasteTextAsync(suggestion.TasteHash!, Ct);
        Assert.Equal(("Only proofs.", true), (text!.Text, text.IsOwners));
        var request = h.Llm.Requests.Single(r => r.Task == "verdict");
        Assert.Contains("Only proofs.", request.SystemPrompt);
        Assert.DoesNotContain(TasteText.Default[..60], request.SystemPrompt);
        Assert.Equal(2, request.UserContent.Split("\n- skip").Length - 1);
    }

    private static async Task<IEnumerable<string>> TagsAsync(Harness h) => (await h.Items.GetGistAsync("item-1", Ct))!.Tags.Select(t => t.Name);

    private static int TagCalls(Harness h) => h.Llm.Requests.Count(r => r.Task == "tags");

    [Fact]
    public async Task The_tags_are_made_last_from_the_title_and_the_gist_and_stored_before_the_item_is_finished()
    {
        var h = await ReadyToProcessAsync();
        ItemStatus? during = null;
        h.Llm.ComputesTags((_, _) =>
        {
            during = h.Item.Status;
            return ["Rye Bread", "video", "baking"];
        });

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal(["gist", "verdict", "tags"], h.Llm.Requests.Select(r => r.Task));
        Assert.Equal(ItemStatus.Summarising, during);
        Assert.Equal((ItemStatus.Done, SuggestionState.Ready), (h.Item.Status, h.Item.SuggestionState));
        Assert.Equal(["rye bread", "baking"], await TagsAsync(h));
        Assert.Contains("Title: A Talk\nTL;DR: Summary.\n", h.Llm.Requests[^1].UserContent);
    }

    [Theory]
    [InlineData("error", 1)]
    [InlineData("away", 3)]
    [InlineData("empty", 1)]
    [InlineData("unusable", 1)]
    [InlineData("exception", 1)]
    public async Task Without_tags_the_item_is_finished_with_its_gist_and_its_verdict(string problem, int calls)
    {
        var h = await ReadyToProcessAsync();
        _ = problem switch
        {
            "error" => h.Llm.FailsTags(LlmErrorKind.InvalidOutput),
            "away" => h.Llm.FailsTags(LlmErrorKind.Unavailable, times: 3),
            "empty" => h.Llm.ReturnsTags(),
            "unusable" => h.Llm.ReturnsTags("video", "", "one two three four"),
            _ => h.Llm.ComputesTags((_, _) => throw new InvalidOperationException("unexpected")),
        };

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Ready, null), (h.Item.Status, h.Item.SuggestionState, h.Item.FailureCode));
        Assert.Empty(await TagsAsync(h));
        Assert.Equal(calls, TagCalls(h));
    }

    [Fact]
    public async Task A_temporary_error_of_the_tag_step_is_tried_again_and_a_missing_verdict_costs_no_tags()
    {
        var h = await ReadyToProcessAsync();
        h.Llm.FailsVerdict(LlmErrorKind.InvalidOutput).FailsTags(LlmErrorKind.Unavailable, times: 2).ReturnsTags("baking");

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Failed), (h.Item.Status, h.Item.SuggestionState));
        Assert.Equal(["baking"], await TagsAsync(h));
    }

    [Fact]
    public async Task A_provider_that_does_not_answer_ends_the_tag_step_after_thirty_seconds_with_all_tries()
    {
        var clock = new FakeTimeProvider(Now);
        var h = await ReadyToProcessAsync(clock);
        using var never = new ManualResetEventSlim();
        h.Llm.FailsTags(LlmErrorKind.Unavailable).ReturnsTagsAfter(never, "too late");

        var running = Task.Run(() => h.Processor.ProcessAsync(h.Item, Ct), Ct);
        await UntilAsync(() => TagCalls(h) == 1);
        for (var second = 1; second < 30; second++)
        {
            await Task.Delay(5, Ct);
            clock.Advance(TimeSpan.FromSeconds(1));
        }

        await UntilAsync(() => TagCalls(h) == 2);
        Assert.False(running.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(1));
        await running.WaitAsync(TimeSpan.FromSeconds(20), Ct);

        // The limit of the step is neither a deleted item nor a restart.
        Assert.Equal((ItemStatus.Done, SuggestionState.Ready, null), (h.Item.Status, h.Item.SuggestionState, h.Item.LeaseOwner));
        Assert.Empty(await TagsAsync(h));
    }

    [Fact]
    public async Task A_restart_during_the_tag_step_stops_the_item_and_does_not_finish_it()
    {
        var h = await ReadyToProcessAsync();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        h.Llm.ComputesTags((_, ct) =>
        {
            stopping.Cancel();
            ct.ThrowIfCancellationRequested();
            return ["baking"];
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Processor.ProcessAsync(h.Item, stopping.Token));

        Assert.Equal(ItemStatus.Summarising, h.Item.Status);
        Assert.Empty(await TagsAsync(h));
    }

    [Theory]
    [InlineData(false, new[] { "tags" })]
    [InlineData(true, new string[0])]
    public async Task After_a_restart_only_what_is_missing_is_made(bool withTags, string[] calls)
    {
        var h = await Harness.CreateAsync();
        var gist = Gist.Create("item-1", "en", "Stored.", "Everyone.", [new("a", 0, null), new("b", 200, null), new("c", 400, null)], [], [], "p", "m", Now, 600);
        gist.SetTags(withTags ? ["stored"] : []);
        await h.Items.SaveGistAsync(gist, Ct);
        var taste = TasteText.Create("text", false, Now);
        await h.Taste.AddSuggestionAsync(Suggestion.Create("s1", "item-1", new VerdictDraft(Verdict.Skip, "Stored too.", false, [], "p", "m"), taste.Hash, [], Now), taste, Ct);
        h.Llm.ReturnsTags("baking");

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Equal((ItemStatus.Done, SuggestionState.Ready), (h.Item.Status, h.Item.SuggestionState));
        Assert.Equal(calls, h.Llm.Requests.Select(r => r.Task));
        Assert.Equal([withTags ? "stored" : "baking"], await TagsAsync(h));
        Assert.Equal("Stored too.", Assert.Single(h.Taste.Suggestions).Reason);
    }

    [Fact]
    public async Task An_item_that_is_deleted_during_the_tag_step_leaves_nothing()
    {
        var h = await ReadyToProcessAsync();
        h.Llm.ComputesTags((_, _) =>
        {
            h.Items.DeleteAsync("item-1", Ct).Wait(Ct);
            return ["baking"];
        });

        await h.Processor.ProcessAsync(h.Item, Ct);

        Assert.Null(await h.Items.GetAsync("item-1", Ct));
        Assert.Null(await h.Items.GetGistAsync("item-1", Ct));
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!condition())
        {
            await Task.Delay(5, patience.Token);
        }
    }
}
