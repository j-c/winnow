using System.Text.Json;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Search;

/// <summary>SC-003: each of these spellings finds a gist that has the other.</summary>
public class SpellingTests
{
    private sealed record Pair(string Rule, string One, string Other);

    private static readonly Pair[] Pairs = JsonSerializer.Deserialize<Pair[]>(
        File.ReadAllText(Path.Combine(RepoPaths.Fixtures, "spellings.json")), JsonSerializerOptions.Web)!;

    public static TheoryData<string, string, string> All => [.. Pairs.Select(p => (p.Rule, p.One, p.Other))];

    [Fact]
    public void There_are_at_least_fifty() => Assert.True(Pairs.DistinctBy(p => (p.One, p.Other)).Count() >= 50, $"Only {Pairs.Length}.");

    [Theory]
    [MemberData(nameof(All))]
    public void Each_spelling_finds_the_other(string rule, string one, string other)
    {
        Assert.NotEmpty(rule);
        Assert.Equal("2", SearchTestData.Titles("Something else", $"All about {other} today", "Nothing").Find(one));
        Assert.Equal("2", SearchTestData.Titles("Something else", $"All about {one} today", "Nothing").Find(other));
    }
}
