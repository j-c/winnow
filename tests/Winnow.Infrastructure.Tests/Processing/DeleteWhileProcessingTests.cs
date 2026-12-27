using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Processing;
using Winnow.Infrastructure.Tests.Persistence;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Processing;

/// <summary>Deleting an item (FR-023): its data goes, work on it is stopped, and a late result is thrown away.</summary>
public sealed class DeleteWhileProcessingTests : IAsyncLifetime
{
    private const string Video = "dQw4w9WgXcQ";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private PersistenceHarness _db = null!;
    private readonly FakeCaptionSource _captions = new();
    private readonly FakeLlmClient _llm = new();
    private readonly RecordingItemEvents _events = new();
    private readonly ProcessingCancellationRegistry _registry = new();

    public async ValueTask InitializeAsync() => _db = await PersistenceHarness.CreateSqliteAsync("wal");

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 2_000);
    }

    private static CaptionContent Content() => new(
        new VideoDetails("Clip", "Chan", null, 600, null, null),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, 60).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]);

    private static GistOutput Gist() => new(
        "Summary.",
        [new KeyPointOutput("a", 0, null), new KeyPointOutput("b", 200, null), new KeyPointOutput("c", 400, null)],
        "audience",
        []);

    private GistPipeline Pipeline() => new(_llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), _db.Clock, NullLogger<GistPipeline>.Instance);

    private TagService Tags() => new(_db.Repository, new TagMaker(_llm, new Catalog()), new TagSettings([]), _db.Clock, NullLogger<TagService>.Instance);

    private ItemProcessor Processor() => new(
        _db.Repository,
        _captions,
        Pipeline(),
        Suggestions(),
        Tags(),
        new Reprocessor(_db.Repository, _db.Taste, Pipeline(), Suggestions(), Tags(), _events, _db.Clock, NullLogger<Reprocessor>.Instance),
        _db.Taste,
        _events,
        new ItemProcessorSettings(20),
        _db.Clock,
        NullLogger<ItemProcessor>.Instance);

    private SuggestionService Suggestions()
    {
        var settings = new GistPipelineSettings("en", 15, 3.0);
        return new SuggestionService(
            _db.Repository, _db.Taste, new AdditionsWriter(_llm, new Catalog(), settings, NullLogger<AdditionsWriter>.Instance), new VerdictMaker(_llm, new Catalog()),
            new TasteDescriptionService(_db.Taste, _db.Clock), _db.Ids, new ProcessingSignal(_db.Clock), _events, new SuggestionSettings([]), _db.Clock, NullLogger<SuggestionService>.Instance);
    }

    private DeleteService Deletes() => new(_db.Repository, _db.Taste, _registry, _events, _db.Clock);

    private ProcessingWorker Worker() => new(
        "worker-1", _db.Queue, Processor(), new ProcessingSignal(_db.Clock), new WinnowOptions(), _db.Clock, NullLogger<ProcessingWorker>.Instance, _registry);

    private async Task<Item> SubmitAsync(string video = Video)
    {
        var item = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", _db.Clock.GetUtcNow());
        await _db.Repository.AddAsync(item, Ct);
        return item;
    }

    [Fact]
    public async Task Deleting_a_finished_item_removes_its_transcript_and_gist_and_keeps_usage_records_without_the_item()
    {
        var item = await SubmitAsync();
        _captions.For(Video, CaptionResult.Success(Content()));
        _llm.Returns(Gist());
        var claimed = (await _db.Queue.ClaimNextAsync("worker-1", TimeSpan.FromMinutes(5), Ct))!;
        await Processor().ProcessAsync(claimed, Ct);
        await _db.Recorder.RecordAsync(new LlmCallRecord
        {
            Id = _db.Ids.NewId(),
            ItemId = item.Id,
            Task = "gist",
            Provider = "main",
            Model = "model",
            LatencyMs = 10,
            Outcome = LlmCallOutcome.Success,
            CreatedAt = _db.Clock.GetUtcNow(),
        }, Ct);
        Assert.NotNull(await _db.Repository.GetGistAsync(item.Id, Ct));

        var deleted = await Deletes().DeleteAsync(item.Id, false, Ct);

        Assert.True(deleted);
        Assert.Null(await _db.Repository.GetAsync(item.Id, Ct));
        Assert.Null(await _db.Repository.GetTranscriptAsync(item.Id, Ct));
        Assert.Null(await _db.Repository.GetGistAsync(item.Id, Ct));
        await using var db = await _db.Factory.CreateDbContextAsync(Ct);
        var record = await db.LlmCalls.AsNoTracking().SingleAsync(Ct);
        Assert.Null(record.ItemId);
        Assert.Contains(new ItemChange(item.Id, ItemChangeKind.Deleted), _events.Changes);
    }

    [Fact]
    public async Task Deleting_an_unknown_item_reports_it_and_publishes_nothing()
    {
        Assert.False(await Deletes().DeleteAsync("nope", false, Ct));
        Assert.Empty(_events.Changes);
    }

    [Fact]
    public async Task A_result_that_arrives_after_the_item_was_deleted_is_discarded_and_the_video_can_be_resubmitted()
    {
        var item = await SubmitAsync();
        using var inCaptions = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var content = Content();
        _captions.For(Video, () =>
        {
            inCaptions.Set();
            release.Wait(Wait);
            return CaptionResult.Success(content);
        });
        _llm.Returns(Gist());
        using var worker = Worker();
        await worker.StartAsync(Ct);
        Assert.True(inCaptions.Wait(Wait), "The worker never reached the captions.");

        await Deletes().DeleteAsync(item.Id, false, Ct);
        release.Set();
        await worker.StopAsync(Ct);

        // The late result is thrown away: nothing was stored, nothing was asked of the model.
        Assert.Null(await _db.Repository.GetAsync(item.Id, Ct));
        Assert.Null(await _db.Repository.GetTranscriptAsync(item.Id, Ct));
        Assert.Null(await _db.Repository.GetGistAsync(item.Id, Ct));
        Assert.Empty(_llm.Requests);

        // Submitting the video again starts afresh, as a new item.
        var again = await SubmitAsync();
        Assert.NotEqual(item.Id, again.Id);
        Assert.Equal(ItemStatus.Queued, (await _db.Repository.GetAsync(again.Id, Ct))!.Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Deleting_a_gist_stops_the_work_on_a_new_one_and_nothing_comes_back(bool rated)
    {
        var item = await SubmitAsync();
        _captions.For(Video, CaptionResult.Success(Content()));
        _llm.Returns(Gist());
        await Processor().ProcessAsync((await _db.Queue.ClaimNextAsync("w", TimeSpan.FromMinutes(5), Ct))!, Ct);
        if (rated)
        {
            await _db.Taste.SaveRatingAsync(Rating.Create(_db.Ids.NewId(), item.Id, Verdict.Skip, null, _db.Clock.GetUtcNow()), isNew: true, Ct);
        }

        var finished = (await _db.Repository.GetAsync(item.Id, Ct))!;
        finished.RequestReprocessing(_db.Clock.GetUtcNow());
        await _db.Repository.RequestReprocessingAsync(finished, Ct);
        using var inTags = new ManualResetEventSlim(false);
        using var stopped = new ManualResetEventSlim(false);
        _llm.Returns(new GistOutput("The late one.", Gist().KeyPoints, "audience", [])).ComputesTags((_, ct) =>
        {
            inTags.Set();
            Assert.True(ct.WaitHandle.WaitOne(Wait));
            stopped.Set();
            throw new OperationCanceledException(ct);
        });
        using var worker = Worker();
        await worker.StartAsync(Ct);
        Assert.True(inTags.Wait(Wait), "The worker never reached the tags.");

        await Deletes().DeleteAsync(item.Id, false, Ct);

        Assert.True(stopped.Wait(Wait), "The work went on.");
        await worker.StopAsync(Ct);
        Assert.Null(await _db.Repository.GetAsync(item.Id, Ct));
        Assert.Equal(rated ? "Summary." : null, (await _db.Repository.GetGistAsync(item.Id, Ct))?.Tldr);
        Assert.Null(await _db.Queue.ClaimNextReprocessingAsync("w", TimeSpan.FromMinutes(5), Ct));
        Assert.Null(await _db.Queue.GetNextDueAtAsync(_db.Clock.GetUtcNow(), Ct));
    }

    [Fact]
    public async Task Deleting_an_item_cancels_the_work_running_on_it()
    {
        var item = await SubmitAsync();
        var claimed = (await _db.Queue.ClaimNextAsync("worker-1", TimeSpan.FromMinutes(5), Ct))!;
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        using var tracking = _registry.Track(claimed.Id, processing);

        await Deletes().DeleteAsync(item.Id, false, Ct);

        Assert.True(processing.IsCancellationRequested);
    }

    [Fact]
    public void Cancelling_an_item_that_is_not_running_or_already_finished_does_nothing()
    {
        var finished = new CancellationTokenSource();
        _registry.Track("item-1", finished).Dispose();
        var disposed = new CancellationTokenSource();
        _ = _registry.Track("item-2", disposed);
        disposed.Dispose();

        Assert.Null(Record.Exception(() => _registry.Cancel("never-seen")));
        Assert.Null(Record.Exception(() => _registry.Cancel("item-1")));
        Assert.Null(Record.Exception(() => _registry.Cancel("item-2")));
        Assert.False(finished.IsCancellationRequested);
        finished.Dispose();
    }
}
