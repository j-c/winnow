using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Evals;

/// <summary>
/// Does a measurement in a gist have its unit when the captions make it clear, no unit when they do not, and never a converted one
/// (001 FR-014a)? A number that the gist leaves out counts for nothing. Code cannot see everything here, so a person reads the lines too.
/// </summary>
internal static class UnitEval
{
    private const int SecondsPerCaption = 20;

    /// <summary>More numbers of a range or a size may stand between a number and its unit: "14 by 10 inches".</summary>
    private const string MoreNumbers = @"(?:[\s-]*(?:–|-|to|and|or|by|×|x)[\s-]*[\d.]+)*[\s-]*";

    private static readonly Dictionary<string, string> Units = new()
    {
        ["F"] = @"(?:°\s?F\b|degrees? Fahrenheit|F\b)",
        ["C"] = @"(?:°\s?C\b|(?:degrees? )?Celsius|C\b)",
        ["in"] = "(?:inch|″|\"|in\\b(?=[.,;)]| wide| high| long| thick|$))", // not "19 in winter"
        ["lb"] = @"(?:lbs?\b|pound)",
        ["g"] = @"(?:g\b|gram|ml\b)",
        ["cm"] = @"(?:cm\b|centimet)",
    };

    /// <summary>"9 degrees" alone chooses no scale.</summary>
    private const string AnyUnit =
        @"(?:(?:°|degrees?)?\s?(?:Celsius|Fahrenheit|[CF]\b)|(?:km|kg|cm|mm|m|g|ft|mi|yds?|lbs?|k)\b|kilo|centi|milli|mile|met(?:er|re)|feet|foot|yard|inch|″|"""
        + @"|in\b(?=[.,;)]| wide| high| tall| long| deep| thick|$)|pound|gram)";

    private sealed record Counts(string Sample, int Named, int Unnamed, int LeftOpen, int Guessed, int Converted);

    public static async Task<int> RunAsync(GistPipeline pipeline, int repeat, int parallel)
    {
        var samples = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "unit-samples.json"))).RootElement.GetProperty("samples");
        var work = from sample in samples.EnumerateArray() from run in Enumerable.Range(1, repeat) select (sample, run);
        var all = new ConcurrentBag<Counts>();
        var failed = 0;
        await Parallel.ForEachAsync(work, new ParallelOptions { MaxDegreeOfParallelism = parallel }, async (w, ct) =>
        {
            ConsoleRecorder.Begin();
            var name = $"{w.sample.GetProperty("id").GetString()} run {w.run}";
            var result = await pipeline.RunAsync(Input(w.sample), ct);
            if (result.Gist is not { } gist)
            {
                Interlocked.Increment(ref failed);
                Console.WriteLine($"   FAIL  {name}: no gist: {result.FailureCode} {result.FailureMessage}");
                return;
            }

            var (counts, lines) = Check(w.sample, gist);
            all.Add(counts);
            Console.WriteLine($"== {name}\n{string.Join('\n', lines)}");
        });

        Console.WriteLine();
        foreach (var sample in all.GroupBy(c => c.Sample).OrderBy(g => g.Key))
        {
            Console.WriteLine($"   {sample.Key}: {sample.Sum(c => c.Named)} of {sample.Sum(c => c.Named + c.Unnamed)} measurements have their unit, "
                + $"{sample.Sum(c => c.Guessed)} of {sample.Sum(c => c.Guessed + c.LeftOpen)} unclear ones were guessed, {sample.Sum(c => c.Converted)} converted");
        }

        var wrong = all.Sum(c => c.Unnamed + c.Guessed + c.Converted);
        Console.WriteLine($"== Units (001 FR-014a): {wrong} wrong in {all.Count} gists");
        return failed + wrong > 0 ? 1 : 0;
    }

    private static GistInput Input(JsonElement sample)
    {
        var captions = sample.GetProperty("captions").EnumerateArray()
            .Select((c, i) => new TranscriptSegment(i * SecondsPerCaption, SecondsPerCaption, c.GetString()!)).ToList();
        var details = new VideoDetails(
            sample.GetProperty("title").GetString(), sample.GetProperty("channel").GetString(), null, captions.Count * SecondsPerCaption, null, null);
        return new GistInput("eval-" + sample.GetProperty("id").GetString(), details, "en", TranscriptKind.Human, captions);
    }

    /// <summary>The lines are those with a number; what is wrong with one stands before it.</summary>
    private static (Counts Counts, IReadOnlyList<string> Lines) Check(JsonElement sample, Gist gist)
    {
        var measurements = sample.GetProperty("measurements").EnumerateArray()
            .Select(m => (Number: m.GetProperty("number").GetString()!, Unit: m.GetProperty("unit").GetString()!)).ToList();
        var unclear = sample.GetProperty("unclear").EnumerateArray().Select(u => u.GetString()!).ToList();
        var converted = sample.GetProperty("converted").GetString()!;
        var counts = new Counts($"{sample.GetProperty("id").GetString()} ({sample.GetProperty("about").GetString()})", 0, 0, 0, 0, 0);
        var lines = new List<string>();
        foreach (var text in gist.KeyPoints.Select(k => k.Text).Concat(gist.Additions!.Select(a => "+ " + a.What)).Prepend(gist.Tldr).Append(gist.Audience))
        {
            var problems = new List<string>();
            foreach (var (number, unit) in measurements)
            {
                var written = Find(text, number).Count;
                var named = Find(text, number, MoreNumbers + Units[unit]).Count;
                counts = counts with { Named = counts.Named + named, Unnamed = counts.Unnamed + written - named };
                problems.AddRange(Enumerable.Repeat($"{number} without {unit}", written - named));
            }

            foreach (var number in unclear)
            {
                var written = Find(text, number).Count;
                var guessed = Find(text, number, MoreNumbers + AnyUnit).Count;
                counts = counts with { LeftOpen = counts.LeftOpen + written - guessed, Guessed = counts.Guessed + guessed };
                problems.AddRange(Enumerable.Repeat($"{number} with a guessed unit", guessed));
            }

            if (converted.Length > 0 && Regex.Matches(text, converted) is { Count: > 0 } found)
            {
                counts = counts with { Converted = counts.Converted + found.Count };
                problems.Add("converted");
            }

            if (problems.Count > 0 || text.Any(char.IsDigit))
            {
                lines.Add($"   {(problems.Count == 0 ? "ok" : "WRONG (" + string.Join(", ", problems) + ")")}  {text}");
            }
        }

        return (counts, lines);
    }

    private static MatchCollection Find(string text, string number, string after = "") =>
        Regex.Matches(text, $@"(?<![\d.,:$]){Regex.Escape(number)}(?![\d:]|[.,]\d){after}");
}
