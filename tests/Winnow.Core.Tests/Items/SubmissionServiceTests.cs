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
}
