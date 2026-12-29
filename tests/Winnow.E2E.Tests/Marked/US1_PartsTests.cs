using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US1: one press plays all marked parts one after the other, and nothing between them.</summary>
public sealed class US1_PartsTests : MarkedTest
{
    /// <summary>Writes down each entry that is the current one from now on, also for a single frame.</summary>
    private static Task WriteDownAsync(IPage page) => page.EvaluateAsync(
        """
        () => {
          window.current = []
          const look = () => {
            const time = document.querySelector('.gist .moment[aria-current] .time')?.textContent.trim()
            if (time && time !== current.at(-1)) current.push(time)
          }
          look()
          new MutationObserver(look).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-current'] })
        }
        """);

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S2_S3_S4_S5_One_press_plays_all_of_them_and_nothing_else(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedThreeAsync());

        await PlayMarked(page).ClickAsync();

        await BeginsAsync(page, Three[0]);
        await Expect(Frame(page)).ToBeFocusedAsync(); // the button that was pressed is gone
        await Expect(PlayMarked(page)).ToHaveCountAsync(0);
        Assert.Equal("100", Player.Setting("start"));
        Assert.Empty(await JumpsAsync(page));

        await ToTheEndOfAsync(page, Three[0]);
        await BeginsAsync(page, Three[1]);
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));

        await ToTheEndOfAsync(page, Three[1]);
        await BeginsAsync(page, Three[2]); // which begins at that very moment
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));

        await ToTheEndOfAsync(page, Three[2]);
        await HasEndedAsync(page);

        await HasPlayedOnlyAsync(page, Three);
        Assert.Single(Player.Loads);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S5_The_last_entry_ends_with_the_video(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLastAsync());
        await PlayMarkedAsync(page, Last);

        await ToTheEndOfAsync(page, Last);

        await HasEndedAsync(page);
        Assert.Empty(await JumpsAsync(page));
        await PlayMarkedAsync(page, Last); // and once more
        Assert.Single(Player.Loads);
    }

    /// <summary>The first part ends at an entry that is not marked. The video touches it for a moment, and that must not be seen.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S6_The_entry_after_a_part_is_never_the_current_one(string engine, string screen)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            First, "Rye at home", additions: [new(300, "The dough on the table", AdditionKind.Substance)], verdict: "skim", marks: ["K1", "A1"], cancellationToken: Ct);
        Part[] parts = [new("0:00", 0, 200), new("5:00", 300, 400)];
        var page = await OpenGistAsync(engine, screen, id);
        await PlayMarkedAsync(page, parts[0]);
        await WriteDownAsync(page);

        await ToTheEndOfAsync(page, parts[0]);
        await BeginsAsync(page, parts[1]);
        await Expect(Current(page)).ToContainTextAsync("Now playing");
        await ToTheEndOfAsync(page, parts[1]);
        await HasEndedAsync(page);

        Assert.Equal(["0:00", "5:00"], await page.EvaluateAsync<string[]>("current"));
        await HasPlayedOnlyAsync(page, parts);
    }

    /// <summary>The fourth of the twelve marked entries ends at a key point that is not marked.</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S6_A_page_that_follows_shows_each_new_one(string engine, string screen)
    {
        var page = await OpenLongAsync(engine, screen);
        Part[] parts = [new("0:45", 45, 85), new("1:25", 85, 125), new("2:05", 125, 165), new("2:45", 165, 200), new("3:25", 205, 245)];
        await PlayMarkedAsync(page, parts[0]);
        await ReadAsync(Current(page), 300);

        foreach (var (before, part) in parts.Zip(parts[1..]))
        {
            await ToTheEndOfAsync(page, before);
            await BeginsAsync(page, part);
            await IsWholeAsync(page);
        }

        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        Assert.Equal(["seekTo 205 true"], await JumpsAsync(page));
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S9_A_part_goes_on_over_what_is_not_marked_and_ends_where_filler_begins(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop, await SeedThreeAsync());
        await PlayMarkedAsync(page, Three[0]);
        await ToTheEndOfAsync(page, Three[0]); // filler
        await BeginsAsync(page, Three[1]);

        await MoveAsync(page, 299); // within the third one, before substance that is not marked
        await MoveAsync(page, 301);

        await AWhileAsync(page);
        await PlaysAsync(page, First, 301);
        await IsCurrentAsync(page, "3:50");
        Assert.Equal(["seekTo 200 true"], await JumpsAsync(page));
    }
}
