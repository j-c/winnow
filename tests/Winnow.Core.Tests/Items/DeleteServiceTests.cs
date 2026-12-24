using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Items;

/// <summary>What happens to a rating when its gist is deleted (003 FR-008).</summary>
public class DeleteServiceTests
{
    private readonly InMemoryItemRepository _items = new();
    private readonly InMemoryTasteRepository _taste = new();
    private readonly RecordingItemEvents _events = new();
    private readonly Cancellations _cancelled = new();

    private sealed class Cancellations : IProcessingCancellation
    {
        public List<string> Ids { get; } = [];

        public void Cancel(string itemId) => Ids.Add(itemId);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DeleteService Service() => new(_items, _taste, _cancelled, _events, TimeProvider.System);

    private async Task AddAsync(bool rated)
    {
        await _items.AddAsync(Item.Create("one", YouTubeVideoId.FromValue("dQw4w9WgXcQ"), "https://youtu.be/x", DateTimeOffset.UtcNow), Ct);
        if (rated)
        {
            _taste.Ratings["one"] = Rating.Create("r", "one", Verdict.Skip, null, DateTimeOffset.UtcNow);
        }
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public async Task A_rating_is_kept_unless_the_owner_wants_it_forgotten(bool rated, bool forget, bool kept)
    {
        await AddAsync(rated);

        Assert.True(await Service().DeleteAsync("one", forget, Ct));

        Assert.Equal(kept ? ["one"] : [], _taste.Removed);
        Assert.Equal(kept, await _items.GetAsync("one", Ct) is not null); // the fake keeps the row; the database hides it
        Assert.Equal([new ItemChange("one", ItemChangeKind.Deleted)], _events.Changes);
        Assert.Equal(["one"], _cancelled.Ids);
    }

    [Fact]
    public async Task Deleting_what_does_not_exist_changes_nothing()
    {
        Assert.False(await Service().DeleteAsync("nope", false, Ct));
        Assert.Empty(_events.Changes);
    }
}
