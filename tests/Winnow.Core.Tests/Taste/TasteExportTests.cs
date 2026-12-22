using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

/// <summary>The export file (contracts/taste-export.md, 003 FR-027).</summary>
public class TasteExportTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 5, 9, 30, 0, TimeSpan.Zero);
    private readonly InMemoryItemRepository _items = new();
    private readonly InMemoryTasteRepository _taste = new();
    private readonly FakeTimeProvider _time = new(Now);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private TasteExport Export => new(_items, _taste, new TasteDescriptionService(_taste, _time), _time);

    private async Task<JsonElement> WriteAsync()
    {
        using var stream = new MemoryStream();
        await Export.WriteAsync(stream, Ct);
        return JsonDocument.Parse(Encoding.UTF8.GetString(stream.ToArray())).RootElement;
    }

    private static string[] Names(JsonElement element) => [.. element.EnumerateObject().Select(p => p.Name)];

    [Fact]
    public async Task Without_ratings_there_is_the_default_description_and_an_empty_list()
    {
        var file = await WriteAsync();

        Assert.Equal("winnow-taste-2027-01-05.json", Export.FileName);
        Assert.Equal(["format", "version", "exportedAt", "description", "ratings"], Names(file));
        Assert.Equal(("winnow-taste", 1, Now), (file.GetProperty("format").GetString(), file.GetProperty("version").GetInt32(), file.GetProperty("exportedAt").GetDateTimeOffset()));
        var description = file.GetProperty("description");
        Assert.Equal((TasteText.Default, true, JsonValueKind.Null), (description.GetProperty("text").GetString(), description.GetProperty("isDefault").GetBoolean(), description.GetProperty("updatedAt").ValueKind));
        Assert.Equal(0, file.GetProperty("ratings").GetArrayLength());
    }

    [Fact]
    public async Task A_rating_has_everything_that_is_kept_of_it()
    {
        await new TasteDescriptionService(_taste, _time).SaveAsync("Mine.", Ct);
        var rated = RatedItems.Rated(
            "one", Verdict.Skim, channel: "Maker", channelUrl: "https://example.com/maker", seconds: 900, watched: true, additions: [new(300, "a proof", AdditionKind.Substance), new(0, "an intro", AdditionKind.Filler)],
            reasons: [.. Enum.GetValues<RatingReason>()], words: "Words", suggested: null, missing: [new(500, 700)]);
        _taste.Rated.Add(rated);
        var text = TasteText.Create("The text back then.", true, Now);
        var earlier = Suggestion.Create("s1", "one", new VerdictDraft(Verdict.Skim, "Then.", false, [new(JumpTarget.Addition, 1), new(JumpTarget.KeyPoint, 2)], "main", "m1"), text.Hash, ["r8", "r9"], Now);
        await _taste.AddSuggestionAsync(earlier, text, Ct);
        await _taste.AddSuggestionAsync(Suggestion.Create("s2", "one", new VerdictDraft(Verdict.Skip, "Now.", true, [], "main", "m2"), "forgotten", [], Now), TasteText.Create("x", false, Now), Ct);
        rated.Rating.Rate(Verdict.Skim, "s1", Now);

        var file = await WriteAsync();

        Assert.Equal((false, Now), (file.GetProperty("description").GetProperty("isDefault").GetBoolean(), file.GetProperty("description").GetProperty("updatedAt").GetDateTimeOffset()));
        var rating = Assert.Single(file.GetProperty("ratings").EnumerateArray());
        Assert.Equal(["id", "ratedAt", "verdict", "reasons", "words", "watched", "source", "gist", "suggestions", "captions"], Names(rating));
        Assert.Equal(("r-one", "skim", "Words", true), (
            rating.GetProperty("id").GetString(), rating.GetProperty("verdict").GetString(), rating.GetProperty("words").GetString(), rating.GetProperty("watched").GetBoolean()));
        Assert.Equal(["gist_was_enough", "needed_the_detail", "not_my_interest", "entertainment_only"], rating.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()));

        var source = rating.GetProperty("source");
        Assert.Equal(["title", "link", "maker", "makerLink", "contentKind", "durationSeconds", "gistDeleted"], Names(source));
        Assert.Equal(("Title of one", "Maker", "https://example.com/maker", "video", 900, false), (
            source.GetProperty("title").GetString(), source.GetProperty("maker").GetString(), source.GetProperty("makerLink").GetString(),
            source.GetProperty("contentKind").GetString(), source.GetProperty("durationSeconds").GetInt32(), source.GetProperty("gistDeleted").GetBoolean()));
        Assert.StartsWith("https://www.youtube.com/watch?v=", source.GetProperty("link").GetString());

        var gist = rating.GetProperty("gist");
        Assert.Equal(["language", "tldr", "audience", "keyPoints", "additions", "missing"], Names(gist));
        Assert.Equal(["startSeconds", "text", "quote"], Names(gist.GetProperty("keyPoints")[0]));
        Assert.Equal([("a proof", "substance"), ("an intro", "filler")], gist.GetProperty("additions").EnumerateArray().Select(a => (a.GetProperty("what").GetString()!, a.GetProperty("kind").GetString()!)).OrderBy(a => a.Item1));

        var missing = Assert.Single(gist.GetProperty("missing").EnumerateArray());
        Assert.Equal((500, 700), (missing.GetProperty("startSeconds").GetInt32(), missing.GetProperty("endSeconds").GetInt32()));

        var suggestions = rating.GetProperty("suggestions").EnumerateArray().ToList();
        Assert.Equal(
            ["answeredByRating", "ofEarlierGist", "verdict", "reason", "closeCall", "jumpTo", "provider", "model", "createdAt", "tasteDescription", "ratingsUsed"], Names(suggestions[0]));
        Assert.Equal([(true, "skim", "The text back then."), (false, "skip", null)], suggestions.Select(s => (s.GetProperty("answeredByRating").GetBoolean(), s.GetProperty("verdict").GetString()!, s.GetProperty("tasteDescription").GetString())));
        Assert.Equal([false, true], suggestions.Select(s => s.GetProperty("closeCall").GetBoolean()));
        Assert.Equal([("addition", 1), ("keyPoint", 2)], suggestions[0].GetProperty("jumpTo").EnumerateArray().Select(j => (j.GetProperty("target").GetString()!, j.GetProperty("ordinal").GetInt32())).OrderBy(j => j.Item1));
        Assert.Equal(["r8", "r9"], suggestions[0].GetProperty("ratingsUsed").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Captions_are_only_there_for_deleted_gists_and_what_is_not_known_is_null()
    {
        var there = RatedItems.Rated("there", channel: null, seconds: null, day: 1);
        var deleted = RatedItems.Rated("deleted", day: 2);
        RatedItems.MarkRemoved(deleted.Item, Now);
        var bare = RatedItems.Rated("bare", day: 0);
        RatedItems.MarkRemoved(bare.Item, Now);
        _taste.Rated.AddRange([there, bare, deleted]);
        foreach (var rated in new[] { there, deleted })
        {
            await _items.SaveTranscriptAsync(Transcript.Create(rated.Item.Id, "de", TranscriptKind.AutoGenerated, [new(1.5, 2, "spoken words")]), Ct);
        }

        var ratings = (await WriteAsync()).GetProperty("ratings").EnumerateArray().ToList();

        Assert.Equal(["r-deleted", "r-there", "r-bare"], ratings.Select(r => r.GetProperty("id").GetString()));
        var captions = ratings[0].GetProperty("captions");
        Assert.Equal(("de", "auto_generated"), (captions.GetProperty("language").GetString(), captions.GetProperty("kind").GetString()));
        var segment = Assert.Single(captions.GetProperty("segments").EnumerateArray());
        Assert.Equal((1.5, 2, "spoken words"), (segment.GetProperty("startSeconds").GetDouble(), segment.GetProperty("durationSeconds").GetDouble(), segment.GetProperty("text").GetString()));
        Assert.All(ratings.Skip(1), r => Assert.Equal(JsonValueKind.Null, r.GetProperty("captions").ValueKind));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null, JsonValueKind.Null), (
            ratings[1].GetProperty("source").GetProperty("maker").ValueKind, ratings[1].GetProperty("source").GetProperty("durationSeconds").ValueKind, ratings[1].GetProperty("gist").GetProperty("additions").ValueKind));
    }

    [Fact]
    public async Task It_is_written_one_rating_at_a_time()
    {
        for (var i = 0; i < 20; i++)
        {
            _taste.Rated.Add(RatedItems.Rated($"item{i:00}", day: i, tldr: new string('x', 5000)));
        }

        using var stream = new LargestWrite();
        await Export.WriteAsync(stream, Ct);

        Assert.InRange(stream.Largest, 5000, 20_000);
        Assert.InRange(stream.Length, 100_000, long.MaxValue);
    }

    /// <summary>Remembers the largest piece that was written at once.</summary>
    private sealed class LargestWrite : MemoryStream
    {
        public int Largest { get; private set; }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Largest = Math.Max(Largest, buffer.Length);
            return base.WriteAsync(buffer, cancellationToken);
        }
    }
}
