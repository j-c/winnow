using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Infrastructure.Persistence;

namespace Winnow.TestSupport;

/// <summary>One gist of a library that nobody has. Verdicts are in lower case, as in the API.</summary>
/// <param name="Done">Otherwise the item failed, and has only its title and channel.</param>
/// <param name="OwnersVerdict">What the owner said that the verdict should have been.</param>
public sealed record InventedGist(
    string Title,
    string? Channel = "The Test Kitchen",
    string Tldr = "Nothing special.",
    IReadOnlyList<KeyPointDraft>? KeyPoints = null,
    IReadOnlyList<Addition>? Additions = null,
    IReadOnlyList<string>? Tags = null,
    string? Verdict = null,
    string? OwnersVerdict = null,
    bool Done = true);

/// <summary>
/// Libraries for the tests of the search: a large one that is always the same, whatever its size, and any gists that a test wants. All of it
/// is invented (009 FR-026).
/// </summary>
public static class InventedLibrary
{
    /// <summary>More than the interface loads at once, so that a search has to look beyond the first page.</summary>
    public const int SeveralPages = 120;

    public const int Large = 2000;

    private static readonly DateTimeOffset Start = new(2024, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private static readonly string[] Subjects =
    [
        "sourdough", "crème brûlée", "smørrebrød", "rye bread", "telescopes", "glaciers", "knitting", "bicycles", "C#", "C++", "Wi-Fi", "tides", "pottery",
        "beekeeping", "map projections", "steam engines", "chess openings", "wind turbines", "origami", "volcanoes",
    ];

    private static readonly string[] Places = ["at high altitude", "for beginners", "in winter", "without a workshop", "in Zürich", "by the sea", "in small rooms", "on a budget"];

    private static readonly string[] Channels = ["The Test Kitchen", "Café Orbit", "B.B.C. of Nowhere", "Slow Machines", "Łódź Lectures", "日本料理教室"];

    private static readonly string[] Words =
    [
        "water", "careful", "slowly", "measure", "temperature", "surface", "pattern", "mistake", "quickly", "material", "balance", "pressure", "handle", "corner",
        "naïve", "façade", "straight", "season", "evening", "weather", "result", "compare", "reason", "simple", "difficult", "ordinary", "wooden", "metal", "gently",
        "observe", "repeat", "spring", "autumn", "northern", "distance", "machine", "signal", "colour", "narrow", "heavy", "light", "early", "later", "window",
    ];

    /// <summary>The first <paramref name="count"/> gists of the library, oldest first.</summary>
    public static IReadOnlyList<InventedGist> Make(int count) => [.. Enumerable.Range(0, count).Select(MakeOne)];

    /// <summary>Puts gists into an empty or older library, oldest first, all at once. Returns their IDs in the same order.</summary>
    public static async Task<IReadOnlyList<string>> StoreAsync(
        IDbContextFactory<WinnowDbContext> factory, IEnumerable<InventedGist> gists, int firstNumber = 1, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        var taste = TasteText.Create(TasteText.Default, isOwners: false, Start);
        List<string> ids = [];
        foreach (var gist in gists)
        {
            var number = firstNumber + ids.Count;
            ids.Add(IdOf(number));
            Add(db, gist, number, taste.Hash);
        }

        await db.SaveChangesAsync(cancellationToken);
        return ids;
    }

    /// <summary>The same in every database, and older than each ID that a test's clock gives.</summary>
    public static string IdOf(int number) => "01J" + number.ToString("D23", CultureInfo.InvariantCulture);

    private static InventedGist MakeOne(int number)
    {
        var random = new Random(number); // the same sequence for the same number, on every machine
        string Pick(string[] from) => from[random.Next(from.Length)];
        string Sentence(int words) => string.Join(' ', Enumerable.Range(0, words).Select(_ => Pick(Words))) + ".";

        var subject = Pick(Subjects);
        var second = Pick(Subjects);
        var title = $"{char.ToUpperInvariant(subject[0])}{subject[1..]} {Pick(Places)}, part {number}";
        var channel = Pick(Channels);
        if (number % 25 == 7)
        {
            return new InventedGist(title, channel, Done: false);
        }

        KeyPointDraft[] points =
        [
            new($"About {second}: {Sentence(24)}", 0, $"we {Sentence(12)}"),
            new(Sentence(26), 200, null),
            new($"Then {Sentence(26)}", 400, $"and {subject} {Sentence(8)}"),
        ];
        return new InventedGist(
            title,
            channel,
            $"What {subject} needs, and why. {Sentence(40)}",
            points,
            number % 5 == 0 ? null : [new Addition(100, $"Shows {second}: {Sentence(8)}", AdditionKind.Substance), new Addition(500, $"An advert for umbrellas. {Sentence(4)}", AdditionKind.Filler)],
            number % 6 == 0 ? [] : [.. new[] { subject.ToLowerInvariant(), second.ToLowerInvariant(), Pick(["craft", "science", "food"]) }.Distinct()],
            number % 11 == 0 ? null : Pick(["watch", "skim", "skip"]),
            number % 7 == 0 ? Pick(["watch", "skim", "skip"]) : null);
    }

    private static void Add(WinnowDbContext db, InventedGist gist, int number, string tasteHash)
    {
        var id = IdOf(number);
        var now = Start.AddHours(number);
        var video = "inv" + number.ToString("D8", CultureInfo.InvariantCulture);
        var item = Item.Create(id, YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", now);
        item.Claim("seed", now.AddMinutes(5), now);
        item.SetVideoDetails(new VideoDetails(gist.Title, gist.Channel, null, 600, null, null), now);
        db.Items.Add(item);
        if (!gist.Done)
        {
            item.Fail(FailureCode.NoCaptions, "No captions.", now);
            return;
        }

        item.BeginSummarising(now);
        item.Complete(now, hasSuggestion: gist.Verdict is not null);
        var stored = Gist.Create(
            id, "en", gist.Tldr, "Anyone.", gist.KeyPoints ?? [new("One", 0, null), new("Two", 200, null), new("Three", 400, null)], [], gist.Additions, "seed", "seed-model", now, 600);
        stored.SetTags(gist.Tags ?? []);
        db.Gists.Add(stored);
        db.Transcripts.Add(Transcript.Create(id, "en", TranscriptKind.Human, [.. new[] { 0, 200, 400, 590 }.Select(at => new TranscriptSegment(at, 10, $"what is said at {at}"))]));

        Suggestion? suggestion = null;
        if (gist.Verdict is not null)
        {
            var verdict = Enum.Parse<Verdict>(gist.Verdict, ignoreCase: true);
            JumpMark[] marks = verdict == Verdict.Skim ? [new JumpMark(JumpTarget.KeyPoint, 1)] : [];
            suggestion = Suggestion.Create("01JS" + number.ToString("D22", CultureInfo.InvariantCulture), id, new VerdictDraft(verdict, "Because.", false, marks, "seed", "seed-model"), tasteHash, [], now);
            db.Suggestions.Add(suggestion);
        }

        if (gist.OwnersVerdict is not null)
        {
            db.Ratings.Add(Rating.Create("01JR" + number.ToString("D22", CultureInfo.InvariantCulture), id, Enum.Parse<Verdict>(gist.OwnersVerdict, ignoreCase: true), suggestion?.Id, now));
        }
    }
}
