using Winnow.Core.Abstractions;
using Winnow.Core.Ids;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

public sealed class SubmissionServiceTests
{
    private sealed class CountingSignal : IProcessingSignal
    {
        public long Version { get; private set; }

        public void Raise() => Version++;

        public Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private readonly InMemoryItemRepository _items = new();
    private readonly CountingSignal _signal = new();
    private readonly RecordingItemEvents _events = new();
    private readonly SubmissionService _service;

    public SubmissionServiceTests() =>
        _service = new SubmissionService(_items, new UlidGenerator(TimeProvider.System), _signal, _events, TimeProvider.System);

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("  https://youtu.be/dQw4w9WgXcQ?si=abc  ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ&t=30s&list=PL1")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ")]
    public async Task A_video_link_is_queued_and_wakes_a_worker(string url)
    {
        var result = await _service.SubmitAsync(url, TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        Assert.False(result.Duplicate);
        Assert.Equal(ItemStatus.Queued, result.Item!.Status);
        Assert.Equal("dQw4w9WgXcQ", result.Item.VideoId);
        Assert.Equal(url.Trim(), result.Item.SubmittedUrl);
        Assert.Same(result.Item, await _items.GetAsync(result.Item.Id, TestContext.Current.CancellationToken));
        Assert.Equal(1, _signal.Version);
        Assert.Equal([new ItemChange(result.Item.Id, ItemChangeKind.Updated)], _events.Changes);
    }

    [Fact]
    public async Task Every_url_form_for_a_video_leads_to_the_same_single_item()
    {
        var first = await _service.SubmitAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ", TestContext.Current.CancellationToken);
        var second = await _service.SubmitAsync("https://youtu.be/dQw4w9WgXcQ?t=5", TestContext.Current.CancellationToken);
        var third = await _service.SubmitAsync("https://www.youtube.com/embed/dQw4w9WgXcQ", TestContext.Current.CancellationToken);

        Assert.False(first.Duplicate);
        Assert.All([second, third], r =>
        {
            Assert.True(r.Duplicate);
            Assert.Same(first.Item, r.Item);
        });
        Assert.Equal(1, _signal.Version);
        Assert.Single(_events.Changes);
        Assert.Single(await _items.ListNewestFirstAsync(null, 10, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/playlist?list=PL123")]
    [InlineData("https://www.youtube.com/@somechannel")]
    public async Task Anything_else_is_rejected_with_a_message_and_nothing_is_queued(string? url)
    {
        var result = await _service.SubmitAsync(url, TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Null(result.Item);
        Assert.Equal(0, _signal.Version);
        Assert.Empty(_events.Changes);
    }

    [Fact]
    public async Task A_very_long_input_is_rejected()
    {
        var url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ&x=" + new string('a', SubmissionService.MaxUrlLength);

        var result = await _service.SubmitAsync(url, TestContext.Current.CancellationToken);

        Assert.False(result.IsValid);
    }

    /// <summary>Another submission of the same video slips in between our lookup and our insert.</summary>
    private sealed class LosingRaceRepository(InMemoryItemRepository inner, Item winner) : IItemRepository
    {
        public async Task AddAsync(Item item, CancellationToken cancellationToken)
        {
            await inner.AddAsync(winner, cancellationToken);
            await inner.AddAsync(item, cancellationToken); // throws DuplicateItemException
        }

        public Task<Item?> GetAsync(string id, CancellationToken cancellationToken) => inner.GetAsync(id, cancellationToken);

        public Task<IReadOnlyList<Item>> GetAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken) => inner.GetAsync(ids, cancellationToken);

        public Task<Item?> GetByVideoIdAsync(string videoId, CancellationToken cancellationToken) => inner.GetByVideoIdAsync(videoId, cancellationToken);

        public Task UpdateAsync(Item item, CancellationToken cancellationToken) => inner.UpdateAsync(item, cancellationToken);

        public Task<IReadOnlyList<Item>> ListNewestFirstAsync(string? beforeId, int limit, CancellationToken cancellationToken) => inner.ListNewestFirstAsync(beforeId, limit, cancellationToken);

        public Task<bool> SetWatchedAsync(string id, DateTimeOffset? at, CancellationToken cancellationToken, bool evenIfRemoved = false) => inner.SetWatchedAsync(id, at, cancellationToken, evenIfRemoved);

        public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken) => inner.DeleteAsync(id, cancellationToken);

        public Task SaveTranscriptAsync(Winnow.Core.Transcripts.Transcript transcript, CancellationToken cancellationToken) => inner.SaveTranscriptAsync(transcript, cancellationToken);

        public Task<Winnow.Core.Transcripts.Transcript?> GetTranscriptAsync(string itemId, CancellationToken cancellationToken) => inner.GetTranscriptAsync(itemId, cancellationToken);

        public Task SaveGistAsync(Winnow.Core.Gists.Gist gist, CancellationToken cancellationToken) => inner.SaveGistAsync(gist, cancellationToken);

        public Task SaveTagsAsync(Winnow.Core.Gists.Gist gist, CancellationToken cancellationToken) => inner.SaveTagsAsync(gist, cancellationToken);

        public Task<Winnow.Core.Tags.LibraryTags> GetLibraryTagsAsync(string exceptItemId, CancellationToken cancellationToken) => inner.GetLibraryTagsAsync(exceptItemId, cancellationToken);

        public Task SaveAdditionsAsync(Winnow.Core.Gists.Gist gist, CancellationToken cancellationToken) => inner.SaveAdditionsAsync(gist, cancellationToken);

        public Task<Winnow.Core.Gists.Gist?> GetGistAsync(string itemId, CancellationToken cancellationToken) => inner.GetGistAsync(itemId, cancellationToken);

        public Task<bool> RequestReprocessingAsync(Item item, CancellationToken cancellationToken) => inner.RequestReprocessingAsync(item, cancellationToken);

        public Task<bool> SaveReprocessingAsync(Item item, string worker, CancellationToken cancellationToken) => inner.SaveReprocessingAsync(item, worker, cancellationToken);

        public Task<bool> ReplaceGistAsync(Item item, string worker, Winnow.Core.Gists.Gist gist, Winnow.Core.Taste.Suggestion suggestion, CancellationToken cancellationToken) =>
            inner.ReplaceGistAsync(item, worker, gist, suggestion, cancellationToken);
    }

    [Fact]
    public async Task US3_A_submission_that_loses_a_race_for_the_same_video_gets_the_winning_item_and_queues_nothing()
    {
        var winner = Item.Create("winner-id", YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ", DateTimeOffset.UtcNow);
        var service = new SubmissionService(new LosingRaceRepository(_items, winner), new UlidGenerator(TimeProvider.System), _signal, _events, TimeProvider.System);

        var result = await service.SubmitAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ", TestContext.Current.CancellationToken);

        Assert.True(result.IsValid);
        Assert.True(result.Duplicate);
        Assert.Same(winner, result.Item);
        Assert.Equal(0, _signal.Version);
        Assert.Empty(_events.Changes);
    }
}
