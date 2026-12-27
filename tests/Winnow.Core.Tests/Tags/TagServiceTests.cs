using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Tags;

/// <summary>A gist gets the tags that the library already has (005 FR-006, FR-007). What goes wrong is tested with the ItemProcessor.</summary>
public class TagServiceTests
{
    private readonly InMemoryItemRepository _items = new();
    private readonly FakeLlmClient _llm = new();
    private readonly FakeTimeProvider _time = new();
    private readonly TagService _service;

    public TagServiceTests() => _service = new TagService(
        _items, new TagMaker(_llm, new Catalog()), new TagSettings([TimeSpan.Zero, TimeSpan.Zero]), _time, NullLogger<TagService>.Instance);

    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 777);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Item> ItemAsync(string id, string language = "en", params string[] tags)
    {
        var item = Item.Create(id, YouTubeVideoId.FromValue(id.PadRight(11, '-')), "https://youtu.be/x", _time.GetUtcNow());
        await _items.AddAsync(item, Ct);
        var gist = Gist.Create(id, language, "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", _time.GetUtcNow(), 600);
        gist.SetTags(tags);
        await _items.SaveGistAsync(gist, Ct);
        return item;
    }

    private async Task<string> TagsAsync(string id) => string.Join(", ", (await _items.GetGistAsync(id, Ct))!.Tags.Select(t => t.Name));

    private string Told => _llm.Requests[^1].UserContent.Split('\n')[1];

    [Fact]
    public async Task The_library_s_spelling_wins_and_new_tags_stay_as_they_are()
    {
        await ItemAsync("other", tags: ["high altitude", "mountains"]);
        var item = await ItemAsync("new");
        _llm.ReturnsTags("High-Altitude", "rope-work");

        await _service.MakeAsync(item, Ct);

        Assert.Equal("high altitude, mountains", Told);
        Assert.Equal("high altitude, rope-work", await TagsAsync("new"));
    }

    [Fact]
    public async Task Of_two_spellings_in_the_library_the_one_that_more_gists_have_is_taken()
    {
        await ItemAsync("one", tags: ["home baking"]);
        await ItemAsync("two", tags: ["home-baking"]);
        await ItemAsync("three", tags: ["home-baking"]);
        var item = await ItemAsync("new");
        _llm.ReturnsTags("homebaking");

        await _service.MakeAsync(item, Ct);

        Assert.Equal("home-baking", Told);
        Assert.Equal("home-baking", await TagsAsync("new"));
    }

    [Fact]
    public async Task Gists_in_every_language_share_their_tags()
    {
        await ItemAsync("german", "de", "baking");
        var item = await ItemAsync("new");

        await _service.MakeAsync(item, Ct);

        Assert.Equal("baking", Told);
    }

    [Fact]
    public async Task A_tag_that_no_gist_has_any_more_is_forgotten()
    {
        await ItemAsync("gone", tags: ["old-fashioned", "baking"]);
        await ItemAsync("kept", tags: ["baking"]);
        await _items.DeleteAsync("gone", Ct);
        var item = await ItemAsync("new");
        _llm.ReturnsTags("old fashioned");

        await _service.MakeAsync(item, Ct);

        Assert.Equal("baking", Told);
        Assert.Equal("old fashioned", await TagsAsync("new"));
    }

    [Fact]
    public async Task A_gist_that_has_tags_keeps_them()
    {
        var item = await ItemAsync("new", tags: ["baking"]);

        await _service.MakeAsync(item, Ct);

        Assert.Empty(_llm.Requests);
        Assert.Equal("baking", await TagsAsync("new"));
    }
}
