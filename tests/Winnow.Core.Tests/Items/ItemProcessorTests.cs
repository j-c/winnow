using Microsoft.Extensions.Logging.Abstractions;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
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

        public static async Task<Harness> CreateAsync(int minimumSpokenWords = 20)
        {
            var h = new Harness();
            h.Item = Item.Create("item-1", YouTubeVideoId.FromValue(VideoId), "https://youtu.be/" + VideoId + "?si=secret", Now);
            await h.Items.AddAsync(h.Item, CancellationToken.None);
            h.Item.Claim("worker-1", Now.AddMinutes(15), Now);
            var events = new Events(h.Item, h.Published);
            var pipeline = new GistPipeline(h.Llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), new FixedTime(), NullLogger<GistPipeline>.Instance);
            h.Processor = new ItemProcessor(h.Items, h.Captions, pipeline, events, new ItemProcessorSettings(minimumSpokenWords), new FixedTime(), NullLogger<ItemProcessor>.Instance);
            return h;
        }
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
        new("Summary.", [new KeyPointOutput("a", 0, null, false), new KeyPointOutput("b", 200, null, false), new KeyPointOutput("c", 400, null, false)], "watch", "Good.", "Everyone.");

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

        var request = Assert.Single(h.Llm.Requests);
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
}
