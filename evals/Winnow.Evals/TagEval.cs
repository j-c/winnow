using System.Collections.Concurrent;
using System.Text.Json;
using Winnow.Core.Gists;
using Winnow.Core.Tags;

namespace Winnow.Evals;

/// <summary>
/// Do two gists on one subject share a tag, and two on unrelated subjects none (005 SC-004)? Of each invented pair, the first gist gets its
/// tags, and then the second one with those in the library: once in a library of its own, and once in one with 1,000 tags more.
/// Then: is the maker's name a tag when, and only when, the gist is about it (FR-004)? Once without a library, and once with that tag in it.
/// </summary>
internal static class TagEval
{
    private sealed record Source(string Id, string Title, string Maker, Gist Gist);

    private sealed record Answer(string Pair, bool SameSubject, bool InLargeLibrary, bool Shares, int FollowRules);

    public static async Task<int> RunAsync(TagMaker maker, int repeat, int parallel, bool onlyMakers)
    {
        var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tag-samples.json"))).RootElement;
        var gists = data.GetProperty("gists").EnumerateArray().Select(Read).ToDictionary(s => s.Id);
        if (onlyMakers)
        {
            return await RunMakersAsync(maker, data, gists, repeat, parallel) > 0 ? 1 : 0;
        }

        List<TagCount> library = [.. data.GetProperty("library").EnumerateObject().Select(t => new TagCount(t.Name, TagRules.KeyOf(t.Name), t.Value.GetInt32()))];
        var pairs = Pairs("sameSubject", true).Concat(Pairs("unrelated", false)).ToList();
        var work = from pair in pairs from large in new[] { false, true } from run in Enumerable.Range(1, repeat) select (pair, large, run);
        var answers = new ConcurrentBag<Answer>();
        var failed = 0;
        await Parallel.ForEachAsync(work, new ParallelOptions { MaxDegreeOfParallelism = parallel }, async (w, ct) =>
        {
            ConsoleRecorder.Begin();
            var known = w.large ? library : [];
            var first = await TagsAsync(maker, w.pair.First.Gist, w.pair.First.Title, new LibraryTags(known), ct);
            var second = await TagsAsync(maker, w.pair.Second.Gist, w.pair.Second.Title, new LibraryTags([.. known, .. first.Tags.Select(n => new TagCount(n, TagRules.KeyOf(n), 1))]), ct);
            if (first.Error is not null || second.Error is not null)
            {
                Interlocked.Increment(ref failed);
                Console.WriteLine($"   FAIL  no tags: {first.Error ?? second.Error}");
                return;
            }

            var shared = first.Tags.Intersect(second.Tags).ToList();
            answers.Add(new Answer($"{w.pair.First.Id} / {w.pair.Second.Id}", w.pair.SameSubject, w.large, shared.Count > 0, new[] { first, second }.Count(t => EvalChecks.RunTags(t.Tags, t.Dropped).All(f => f.Passed))));
            Console.WriteLine($"   {(w.large ? "large" : "alone")}  {w.pair.First.Id}: {string.Join(", ", first.Tags)}  |  {w.pair.Second.Id}: {string.Join(", ", second.Tags)}  |  shared: {(shared.Count == 0 ? "none" : string.Join(", ", shared))}");
        });

        Console.WriteLine();
        Console.WriteLine("== Pairs that share a tag (005 SC-004: at least 9 of 10 runs on the same subject, at most 1 of 10 on unrelated ones)");
        foreach (var group in answers.GroupBy(a => (a.SameSubject, a.InLargeLibrary)).OrderByDescending(g => g.Key.SameSubject).ThenBy(g => g.Key.InLargeLibrary))
        {
            Console.WriteLine($"   {(group.Key.SameSubject ? "same subject" : "unrelated"),-12} {(group.Key.InLargeLibrary ? $"with {library.Count} other tags" : "alone"),-22} {group.Count(a => a.Shares)} of {group.Count()}");
            foreach (var pair in group.GroupBy(a => a.Pair).Where(p => p.Any(a => a.Shares != group.Key.SameSubject)).OrderBy(p => p.Key))
            {
                Console.WriteLine($"      {pair.Key}: {pair.Count(a => a.Shares)} of {pair.Count()}");
            }
        }

        Console.WriteLine($"   {answers.Sum(a => a.FollowRules)} of {2 * answers.Count} gists have 3 to 5 tags that follow the rules (SC-003: at least 95%)");

        failed += await RunMakersAsync(maker, data, gists, repeat, parallel);
        return failed > 0 ? 1 : 0;

        IEnumerable<(Source First, Source Second, bool SameSubject)> Pairs(string name, bool same) =>
            data.GetProperty(name).EnumerateArray().Select(p => (gists[p[0].GetString()!], gists[p[1].GetString()!], same));
    }

    /// <returns>How many runs gave no tags.</returns>
    private static async Task<int> RunMakersAsync(TagMaker maker, JsonElement data, Dictionary<string, Source> gists, int repeat, int parallel)
    {
        var failed = 0;
        var named = new ConcurrentBag<(string Id, bool IsSubject, bool HasName)>();
        var makers = from m in data.GetProperty("makerAsTag").EnumerateArray() from known in new[] { false, true } from run in Enumerable.Range(1, repeat)
                     select (Source: gists[m.GetProperty("gist").GetString()!], IsSubject: m.GetProperty("isSubject").GetBoolean(), Known: known);
        await Parallel.ForEachAsync(makers, new ParallelOptions { MaxDegreeOfParallelism = parallel }, async (m, ct) =>
        {
            ConsoleRecorder.Begin();
            var name = m.Source.Maker.ToLowerInvariant();
            var (tags, _, error) = await TagsAsync(maker, m.Source.Gist, m.Source.Title, new LibraryTags(m.Known ? [new TagCount(name, TagRules.KeyOf(name), 3)] : []), ct);
            if (error is not null)
            {
                Interlocked.Increment(ref failed);
                Console.WriteLine($"   FAIL  no tags: {error}");
                return;
            }

            named.Add((m.Source.Id, m.IsSubject, tags.Contains(name)));
            Console.WriteLine($"   {(m.Known ? "known" : "new  ")}  {m.Source.Id}: {string.Join(", ", tags)}");
        });

        Console.WriteLine();
        Console.WriteLine("== The maker's name is a tag (005 FR-004: when the gist is about it, and never otherwise)");
        foreach (var gist in named.GroupBy(n => (n.IsSubject, n.Id)).OrderByDescending(g => g.Key.IsSubject).ThenBy(g => g.Key.Id))
        {
            Console.WriteLine($"   {(gist.Key.IsSubject ? "the subject" : "another subject"),-16} {gist.Key.Id,-16} {gist.Count(n => n.HasName)} of {gist.Count()}");
        }

        return failed;
    }

    /// <summary>The tags of one gist as the app would store them, and those of the answer that it would drop.</summary>
    public static async Task<(IReadOnlyList<string> Tags, IReadOnlyList<string> Dropped, string? Error)> TagsAsync(
        TagMaker maker, Gist gist, string? title, LibraryTags library, CancellationToken cancellationToken)
    {
        var result = await maker.MakeAsync(gist, title, library, cancellationToken);
        if (result.Answer is not { } answer)
        {
            return ([], [], result.Error?.ToString());
        }

        var names = TagRules.Accept(answer);
        var used = names.Select(TagRules.KeyOf).ToHashSet();
        return (library.Spell(names), [.. answer.Where(name => !used.Remove(TagRules.KeyOf(name)))], null);
    }

    private static Source Read(JsonElement g)
    {
        var id = g.GetProperty("id").GetString()!;
        var points = g.GetProperty("keyPoints").EnumerateArray().Select((k, i) => new KeyPointDraft(k.GetString()!, i * 120, null));
        return new Source(
            id, g.GetProperty("title").GetString()!, g.GetProperty("maker").GetString()!,
            Gist.Create(id, "en", g.GetProperty("tldr").GetString()!, "invented", [.. points], [], [], "invented", "invented", DateTimeOffset.UnixEpoch, 600));
    }
}
