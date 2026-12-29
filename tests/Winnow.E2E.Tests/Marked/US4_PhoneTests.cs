using Microsoft.Playwright;
using Winnow.E2E.Tests.Player;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US4 on a phone, where key points and transcript scroll together: the page follows the one that is being read (FR-023).</summary>
public sealed class US4_PhoneTests : TranscriptTest
{
    private static ILocator Fold(IPage page) => Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new("^Transcript") });

    private static async Task OpenTranscriptAsync(IPage page)
    {
        await Fold(page).ClickAsync();
        await Expect(Fold(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(Lines(page)).Not.ToHaveCountAsync(0);
    }

    /// <summary>Scrolls as a finger does, until this block stands so far below the player.</summary>
    private static async Task ReadAtAsync(IPage page, ILocator block, double below) =>
        await ReadAsync(block, (await SeenAsync(page)).Top - (await RestsAsync(page.Locator(".bar"))).Bottom + below);

    /// <summary>The transcript is open and being read, and the video plays from the third key point.</summary>
    private async Task<IPage> ReadTranscriptAsync(string engine, string screen)
    {
        var page = await OpenLongAsync(engine, screen, Screens.Named(screen).Height);
        await OpenTranscriptAsync(page);
        await Entries(page).Nth(2).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "1:25");
        await IsSpokenAsync(page, 8);
        await ReadAtAsync(page, Lines(page).Nth(8), 100);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        return page;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.PhoneOnItsSide)]
    public async Task US4_S5_Whoever_reads_the_transcript_is_taken_along_there(string engine, string screen)
    {
        var page = await ReadTranscriptAsync(engine, screen);

        foreach (var line in new[] { 9, 10, 11, 12, 13, 17, 21, 22, 25 }) // over several key points
        {
            await StandIn.DoAsync(page, $"move({line * 10} - 0.8)");
            await CanReadOnAsync(page, line);
        }

        Assert.False(await IsInSightAsync(page, Current(page)));
        await Expect(BackToNow(page)).ToHaveCountAsync(0);

        // And with what the owner presses at the player.
        await MarkedPoints(page).ClickAsync();
        await Next(page).ClickAsync();
        await CanReadOnAsync(page, 28); // the next one begins at 4:45
        await Previous(page).ClickAsync();
        await PressAsync(page, 485);
        await CanReadOnAsync(page, 48);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US4_S6_Whoever_reads_the_key_points_stays_there(string engine, bool isOpen)
    {
        var page = await OpenLongAsync(engine, Screens.Phone);
        if (isOpen)
        {
            await OpenTranscriptAsync(page);
        }

        await ReadAtAsync(page, Entries(page).Nth(2), 200);
        await Entries(page).Nth(2).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "1:25");
        await Expect(Fold(page)).ToHaveAttributeAsync("aria-expanded", isOpen ? "true" : "false");

        foreach (var entry in FromTheThird[1..5])
        {
            await RunsIntoAsync(page, entry);
            await IsWholeAsync(page);
        }

        await PressAsync(page, 485);
        await IsCurrentAsync(page, "8:05");
        await IsWholeAsync(page);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        await Expect(Fold(page)).ToHaveAttributeAsync("aria-expanded", isOpen ? "true" : "false");
    }

    /// <summary>The last key point stands right above the transcript, so both can be in sight.</summary>
    [Theory]
    [EveryEngine]
    public async Task When_both_are_in_sight_the_key_points_count(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.LargePhone, await SeedThreeAsync());
        await OpenTranscriptAsync(page);
        await Time(KeyPoints(page), "0:00").ClickAsync();
        await IsSpokenAsync(page, 0);
        await StandIn.DoAsync(page, "move(401)");
        await IsCurrentAsync(page, "6:40");
        await IsSpokenAsync(page, 40);
        await StandIn.DoAsync(page, "move(1)");
        await IsCurrentAsync(page, "0:00");
        await page.EvaluateAsync("() => { for (const e of document.querySelectorAll('.notes, .moment:not([aria-current])')) e.style.display = 'none' }"); // so that they are near each other
        await ReadAtAsync(page, Current(page), 60);
        Assert.True(await IsInSightAsync(page, Current(page)) && await IsInSightAsync(page, Spoken(page)), "They are not both in sight.");
        var place = await ScrolledToAsync(page);

        for (var line = 1; line <= 9; line++) // up to the next key point
        {
            await StandIn.DoAsync(page, $"move({line * 10} - 0.5)");
            await IsSpokenAsync(page, line);
        }

        Assert.False(await IsInSightAsync(page, Spoken(page)));
        Assert.Equal(place, await ScrolledToAsync(page));
        await Expect(BackToNow(page)).ToHaveCountAsync(0); // the key point is there
    }

    [Theory]
    [EveryEngine]
    public async Task There_is_one_Back_to_now_and_it_leads_to_what_was_read_last(string engine)
    {
        var page = await ReadTranscriptAsync(engine, Screens.Phone);
        await StandIn.DoAsync(page, "move(98)");
        await IsSpokenAsync(page, 9);
        await StandIn.DoAsync(page, "pause()");

        await ScrollToAsync(page, 0);
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 1:30"); // the line
        await BackToNow(page).ClickAsync();
        await CanReadOnAsync(page, 9);
        await Expect(Spoken(page).GetByRole(AriaRole.Link)).ToBeFocusedAsync();
        await Expect(BackToNow(page)).ToHaveCountAsync(0);

        // Now the key points are read.
        await ReadAtAsync(page, Current(page), 200);
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
        await ScrollToAsync(page, 0);
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 1:25"); // the key point
        await BackToNow(page).ClickAsync();
        await IsWholeAsync(page);
        await Expect(Current(page).Locator(".time")).ToBeFocusedAsync();
        await Expect(BackToNow(page)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task Whoever_reads_neither_is_left_alone(string engine)
    {
        var page = await ReadTranscriptAsync(engine, Screens.Phone);
        await ScrollToAsync(page, 0);
        await RestsAsync(Title(page));

        foreach (var line in new[] { 10, 14, 22 })
        {
            await StandIn.DoAsync(page, $"move({line * 10} - 0.8)");
            await IsSpokenAsync(page, line);
        }

        await AWhileAsync(page);
        Assert.Equal(0, await ScrolledToAsync(page));
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 3:40");
    }

    [Theory]
    [EveryEngine]
    public async Task When_the_transcript_is_closed_while_it_is_followed_the_key_point_is_what_is_left(string engine)
    {
        var page = await ReadTranscriptAsync(engine, Screens.Phone);
        await StandIn.DoAsync(page, "pause()");

        await Fold(page).EvaluateAsync("button => button.click()"); // it is far above, and a test would scroll to it

        await Expect(Spoken(page)).ToHaveCountAsync(0);
        await Expect(BackToNow(page)).ToHaveTextAsync("Back to now · 1:25");
        await BackToNow(page).ClickAsync();
        await IsWholeAsync(page);

        // Opened again, it is not what is followed.
        await Fold(page).EvaluateAsync("button => button.click()");
        await IsSpokenAsync(page, 8);
        await StandIn.DoAsync(page, "move(204.5)");
        await StandIn.DoAsync(page, "play()");
        await IsCurrentAsync(page, "3:25");
        await IsWholeAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task Turned_on_its_side_it_goes_on_with_the_same(string engine)
    {
        var page = await ReadTranscriptAsync(engine, Screens.Phone);
        foreach (var (width, height, line) in new[] { (740, 360, 12), (360, 740, 20), (740, 360, 30) })
        {
            await ResizeAsync(page, width, height);
            await StandIn.DoAsync(page, $"move({line * 10} - 0.8)");
            await CanReadOnAsync(page, line);
            await Expect(BackToNow(page)).ToHaveCountAsync(0);
        }
    }
}
