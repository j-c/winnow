using Winnow.Core.Items;
using Winnow.Infrastructure.Processing;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Persistence;

/// <summary>Duplicate detection against the real unique index on <c>Item.VideoId</c> (FR-004).</summary>
public sealed class DuplicateSubmissionTests : IAsyncLifetime
{
    private PersistenceHarness _db = null!;

    public async ValueTask InitializeAsync() => _db = await PersistenceHarness.CreateSqliteAsync("wal");

    public async ValueTask DisposeAsync() => await _db.DisposeAsync();

    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private SubmissionService Service() => new(_db.Repository, _db.Ids, new ProcessingSignal(_db.Clock), new RecordingItemEvents(), _db.Clock);

    [Fact]
    public async Task Adding_a_second_item_for_the_same_video_raises_the_duplicate_exception()
    {
        var first = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ", _db.Clock.GetUtcNow());
        var second = Item.Create(_db.Ids.NewId(), YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/dQw4w9WgXcQ?t=1", _db.Clock.GetUtcNow());
        await _db.Repository.AddAsync(first, Ct);

        var ex = await Assert.ThrowsAsync<DuplicateItemException>(() => _db.Repository.AddAsync(second, Ct));

        Assert.Equal("dQw4w9WgXcQ", ex.VideoId);
    }

    [Fact]
    public async Task Concurrent_submissions_of_one_video_create_exactly_one_item()
    {
        var service = Service();
        var forms = new[]
        {
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://youtu.be/dQw4w9WgXcQ", "https://m.youtube.com/watch?v=dQw4w9WgXcQ&t=9s",
            "https://www.youtube.com/shorts/dQw4w9WgXcQ", "https://www.youtube.com/embed/dQw4w9WgXcQ", "https://youtu.be/dQw4w9WgXcQ?si=x",
            "https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL1", "https://youtu.be/dQw4w9WgXcQ?t=5",
        };

        var results = await Task.WhenAll(forms.Select(link => Task.Run(() => service.SubmitAsync(link, Ct), Ct)));

        Assert.All(results, r => Assert.True(r.IsValid));
        Assert.Single(results, r => !r.Duplicate);
        Assert.Single(results.Select(r => r.Item!.Id).Distinct());
        Assert.Single(await _db.Repository.ListNewestFirstAsync(null, 10, Ct));
    }

    [Fact]
    public async Task A_resubmission_of_a_finished_video_returns_it_without_a_new_item()
    {
        var service = Service();
        var first = await service.SubmitAsync("https://youtu.be/dQw4w9WgXcQ", Ct);
        var again = await service.SubmitAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=1s", Ct);

        Assert.True(again.Duplicate);
        Assert.Equal(first.Item!.Id, again.Item!.Id);
        Assert.Single(await _db.Repository.ListNewestFirstAsync(null, 10, Ct));
    }

    [Fact]
    public async Task A_video_can_be_submitted_again_after_its_item_is_deleted()
    {
        var service = Service();
        var first = await service.SubmitAsync("https://youtu.be/dQw4w9WgXcQ", Ct);
        await _db.Repository.DeleteAsync(first.Item!.Id, Ct);

        var again = await service.SubmitAsync("https://youtu.be/dQw4w9WgXcQ", Ct);

        Assert.False(again.Duplicate);
        Assert.NotEqual(first.Item.Id, again.Item!.Id);
    }
}
