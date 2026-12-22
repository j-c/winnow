using System.Collections.Concurrent;
using System.Text.Json;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Evals;

/// <summary>
/// Do ratings teach the verdict step somebody's taste (003 SC-004), and what do they take (SC-011)? Three invented owners with fixed rules
/// rate invented videos; then the step judges ten videos they have not rated, without ratings, with ten and with thirty.
/// </summary>
internal static class TasteEval
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed record Video(string Use, string Type, Item Item, Gist Gist);

    private sealed record Answer(string Owner, int Ratings, int Run, bool Agrees, long WeightedTokens);

    public static async Task<int> RunAsync(VerdictMaker maker, int repeat, int parallel)
    {
        var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "taste-samples.json"))).RootElement;
        var videos = data.GetProperty("gists").EnumerateArray().Select(Read).ToList();
        var defaults = data.GetProperty("defaultVerdicts");
        var ten = videos.Where(v => v.Use == "rated_10").ToList();
        var thirty = ten.Concat(videos.Where(v => v.Use == "rated_30")).ToList();
        var judged = videos.Where(v => v.Use == "judged").ToList();
        var work = from owner in data.GetProperty("owners").EnumerateObject()
                   from rated in new[] { [], ten, thirty }
                   from run in Enumerable.Range(1, repeat)
                   from video in judged
                   select (Owner: owner, Rated: rated, Run: run, Video: video);
        var answers = new ConcurrentBag<Answer>();
        var failed = 0;
        await Parallel.ForEachAsync(work, new ParallelOptions { MaxDegreeOfParallelism = parallel }, async (w, ct) =>
        {
            var usage = ConsoleRecorder.Begin();
            var ratings = RatingSelector.Select(w.Video.Item, w.Rated.Select((v, i) => Rate(v, w.Owner.Value, defaults, i)), SuggestionSettings.DefaultRatingLimit);
            var result = await maker.MakeAsync(w.Video.Gist, w.Video.Item.DurationSeconds, TasteText.Default, ratings, ct);
            if (result.Verdict is null)
            {
                Interlocked.Increment(ref failed);
                Console.WriteLine($"   FAIL  no verdict: {result.Error}");
                return;
            }

            var wanted = VerdictOf(w.Owner.Value, w.Video.Type);
            answers.Add(new Answer(w.Owner.Name, ratings.Count, w.Run, result.Verdict.Verdict == wanted, usage.Weighted));
            if (result.Verdict.Verdict != wanted)
            {
                Console.WriteLine($"   {w.Owner.Name} with {ratings.Count} ratings, {w.Video.Item.Title}: {result.Verdict.Verdict}, wanted {wanted}: {result.Verdict.Reason}");
            }
        });

        Console.WriteLine();
        Console.WriteLine("== Agreement with invented owners on ten videos they have not rated (003 SC-004: at least 8 with ten ratings, and more than without)");
        foreach (var owner in answers.GroupBy(a => a.Owner))
        {
            var counts = owner.GroupBy(a => a.Ratings).OrderBy(g => g.Key).Select(g => $"{g.Key} ratings: {string.Join(" ", g.GroupBy(a => a.Run).OrderBy(r => r.Key).Select(r => r.Count(a => a.Agrees)))}");
            Console.WriteLine($"   {owner.Key,-10} {string.Join("   ", counts)}");
        }

        var plain = answers.Where(a => a.Ratings == 0).Average(a => a.WeightedTokens);
        var full = answers.Where(a => a.Ratings == 30).Average(a => a.WeightedTokens);
        Console.WriteLine($"   Weighted tokens of a verdict: {plain:0} without ratings, {full:0} with 30. Add the difference of {full - plain:0} to each gist of the samples for SC-011.");
        return failed > 0 ? 1 : 0;
    }

    private static Video Read(JsonElement g)
    {
        var id = g.GetProperty("id").GetString()!;
        var seconds = g.GetProperty("minutes").GetInt32() * 60;
        var item = Item.Create(id, YouTubeVideoId.FromValue(id.PadRight(11, '-')), "https://www.youtube.com/watch?v=" + id.PadRight(11, '-'), Start);
        item.Claim("eval", Start.AddMinutes(5), Start);
        item.SetVideoDetails(new VideoDetails($"{id} ({g.GetProperty("type").GetString()})", g.GetProperty("maker").GetString(), null, seconds, null, null), Start);
        if (g.GetProperty("watched").GetBoolean())
        {
            RatedItems.MarkWatched(item, Start);
        }

        var additions = g.GetProperty("additions").EnumerateArray().Select(a => new Addition(
            a.GetProperty("startSeconds").GetInt32(), a.GetProperty("what").GetString()!, a.GetProperty("kind").GetString() == "filler" ? AdditionKind.Filler : AdditionKind.Substance));
        var points = g.GetProperty("keyPoints").EnumerateArray().Select(k => new KeyPointDraft(k.GetProperty("text").GetString()!, k.GetProperty("startSeconds").GetInt32(), null));
        var gist = Gist.Create(id, "en", g.GetProperty("tldr").GetString()!, g.GetProperty("audience").GetString()!, [.. points], [], [.. additions], "invented", "invented", Start, seconds);
        return new Video(g.GetProperty("use").GetString()!, g.GetProperty("type").GetString()!, item, gist);
    }

    private static Verdict VerdictOf(JsonElement owner, string type) =>
        Enum.Parse<Verdict>(owner.GetProperty("verdicts").GetProperty(type).GetProperty("verdict").GetString()!, ignoreCase: true);

    private static RatedItem Rate(Video video, JsonElement owner, JsonElement defaults, int index)
    {
        var suggested = Enum.Parse<Verdict>(defaults.GetProperty(video.Type)[0].GetString()!, ignoreCase: true);
        var answered = Suggestion.Create(
            "s" + video.Item.Id, video.Item.Id, new VerdictDraft(suggested, "invented", false, suggested == Verdict.Skim ? [new(JumpTarget.KeyPoint, 1)] : [], "invented", "invented"), "invented", [], Start);
        var rating = Rating.Create("r" + video.Item.Id, video.Item.Id, VerdictOf(owner, video.Type), answered.Id, Start.AddDays(index));
        RatingReason? reason = owner.GetProperty("verdicts").GetProperty(video.Type).GetProperty("reason").GetString() switch
        {
            "the gist was enough" => RatingReason.GistWasEnough,
            "needed the detail" => RatingReason.NeededTheDetail,
            "not my interest" => RatingReason.NotMyInterest,
            "entertainment only" => RatingReason.EntertainmentOnly,
            _ => null,
        };
        rating.Explain(reason is null ? [] : [reason.Value], null);
        return new RatedItem(rating, video.Item, video.Gist, answered);
    }
}
