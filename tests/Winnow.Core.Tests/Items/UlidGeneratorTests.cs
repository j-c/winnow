using System.Text.RegularExpressions;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Ids;

namespace Winnow.Core.Tests.Items;

public partial class UlidGeneratorTests
{
    [GeneratedRegex("^[0-7][0-9A-HJKMNP-TV-Z]{25}$")]
    private static partial Regex UlidPattern();

    [Fact]
    public void Generates_26_character_crockford_ulids()
    {
        var generator = new UlidGenerator(new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56)));

        Assert.Matches(UlidPattern(), generator.NewId());
    }

    [Fact]
    public void Ids_in_the_same_millisecond_are_unique_and_sort_in_generation_order()
    {
        var generator = new UlidGenerator(new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56)));

        var ids = Enumerable.Range(0, 2000).Select(_ => generator.NewId()).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(ids, ids.OrderBy(i => i, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void Later_ids_sort_after_earlier_ones_across_time()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(56));
        var generator = new UlidGenerator(clock);
        var first = generator.NewId();

        clock.Advance(TimeSpan.FromMilliseconds(1));
        var second = generator.NewId();
        clock.Advance(TimeSpan.FromDays(400));
        var third = generator.NewId();

        Assert.True(string.CompareOrdinal(first, second) < 0);
        Assert.True(string.CompareOrdinal(second, third) < 0);
    }

    [Fact]
    public void A_clock_that_goes_backwards_still_produces_increasing_ids()
    {
        var clock = new SettableClock { Now = DateTimeOffset.UnixEpoch.AddYears(56) };
        var generator = new UlidGenerator(clock);
        var first = generator.NewId();

        clock.Now = clock.Now.AddSeconds(-5);

        Assert.True(string.CompareOrdinal(first, generator.NewId()) < 0);
    }

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
