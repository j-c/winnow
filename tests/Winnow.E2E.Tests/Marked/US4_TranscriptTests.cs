using Microsoft.Playwright;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US4 in columns: the line that is being spoken is highlighted, and the transcript goes along until the owner scrolls away.</summary>
public sealed class US4_TranscriptTests : TranscriptTest
{
    private async Task<IPage> OpenLongTranscriptAsync(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen, await SeedLongTranscriptAsync());
        await Expect(Lines(page)).ToHaveCountAsync(360);
        return page;
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US4_S1_S3_It_goes_along_and_one_can_always_read_on(string engine, string screen)
    {
        var page = await OpenLongTranscriptAsync(engine, screen);
        await Expect(Spoken(page)).ToHaveCountAsync(0);

        await Time(KeyPoints(page), "3:20").ClickAsync();
        await CanReadOnAsync(page, 20);
        await Expect(Time(KeyPoints(page), "3:20")).ToBeFocusedAsync();

        var (places, last) = (0, await TranscriptScrolledAsync(page));
        for (var line = 21; line <= 40; line++)
        {
            await RestsAsync(Current(page));
            var gist = await ScrolledToAsync(page);
            await StandIn.DoAsync(page, $"move({line * 10} - 0.8)");
            await CanReadOnAsync(page, line);
            var now = await TranscriptScrolledAsync(page);
            places += now == last ? 0 : 1;
            last = now;
            if (!Three.Any(part => part.Start == line * 10) && line is not 30 and not 40)
            {
                Assert.Equal(gist, await ScrolledToAsync(page)); // it follows the key points, and one of those did not begin here
            }
        }

        Assert.InRange(places, 1, 10); // of 20 lines
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
        await StandIn.DoAsync(page, "pause()");
        await AWhileAsync(page);
        await IsSpokenAsync(page, 40);
        await Expect(Time(KeyPoints(page), "3:20")).ToBeFocusedAsync();

        await ClosePlayer(page).ClickAsync();
        await Expect(Spoken(page)).ToHaveCountAsync(0);
        await AWhileAsync(page, 200);
        Assert.Equal(last, await TranscriptScrolledAsync(page));
    }

    /// <summary>In a window that is too low for four lines under the video, the one that is spoken is the first that one can read.</summary>
    [Theory]
    [EveryEngine]
    public async Task Where_only_a_few_lines_fit_the_one_that_is_spoken_stands_at_the_top(string engine)
    {
        var page = await OpenLongTranscriptAsync(engine, Screens.Laptop);
        await ResizeAsync(page, 1440, 600);
        await PlayMarkedAsync(page, Three[0]);

        foreach (var line in new[] { 11, 12 })
        {
            await StandIn.DoAsync(page, $"move({line * 10} - 0.8)");
            await IsSpokenAsync(page, line);
            var (top, bottom) = await RestsAsync(Spoken(page));
            var seen = await SeenOfTranscriptAsync(page);
            Assert.Equal(seen.Top, top, 1d);
            Assert.True(bottom < seen.Bottom, "It cannot be read as a whole.");
        }
    }

    /// <summary>FR-021: wherever the transcript was scrolled to before.</summary>
    [Theory]
    [EveryEngine]
    public async Task US4_S2_It_goes_to_the_moment_wherever_the_owner_sends_the_video(string engine)
    {
        var page = await OpenLongTranscriptAsync(engine, Screens.Laptop);

        await FromAfarAsync(() => PlayMarked(page).ClickAsync(), 10);
        await FromAfarAsync(() => Next(page).ClickAsync(), 20);
        await StandIn.DoAsync(page, "move(201)");
        await StandIn.DoAsync(page, "pause()"); // it has only just begun, however slow this computer is
        await FromAfarAsync(() => Previous(page).ClickAsync(), 10);
        await FromAfarAsync(() => Time(KeyPoints(page), "6:40").ClickAsync(), 40);
        await FromAfarAsync(() => MarkedPoints(page).ClickAsync(), 10); // after the last one, the first begins
        await FromAfarAsync(PressAt300Async, 23); // in the third part, which begins at 3:50

        await ClosePlayer(page).ClickAsync();
        await FromAfarAsync(() => PlayVideo(page).ClickAsync(), 0);

        async Task FromAfarAsync(Func<Task> press, int line)
        {
            await ScrollTranscriptAsync(page, 9000);
            Assert.False(await IsInSightAsync(page, Lines(page).Nth(line)));
            await press();
            await CanReadOnAsync(page, line);
            await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
        }

        async Task PressAt300Async()
        {
            var line = (await page.Locator(".timeline-line:visible").BoundingBoxAsync())!;
            await page.Mouse.ClickAsync((float)(line.X + (line.Width * 300 / 3600)), line.Y + (line.Height / 2));
        }
    }

    /// <summary>What does not send the video anywhere does not move the transcript either.</summary>
    [Theory]
    [EveryEngine]
    public async Task US4_S4_Whoever_has_scrolled_away_stays_there_until_Back_to_now(string engine)
    {
        var page = await OpenLongTranscriptAsync(engine, Screens.Laptop);
        await PlayMarkedAsync(page, Three[0]);
        await CanReadOnAsync(page, 10);

        await ScrollTranscriptAsync(page, 5000);
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 1:40");
        await StandIn.DoAsync(page, "move(109.5)");
        await IsSpokenAsync(page, 11);
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 1:50");
        await ToTheEndOfAsync(page, Three[0]); // Winnow goes on by itself
        await BeginsAsync(page, Three[1]);
        await IsSpokenAsync(page, 20);
        await WholeVideo(page).ClickAsync();
        await MarkedPoints(page).ClickAsync();
        await AWhileAsync(page);
        Assert.Equal(5000, await TranscriptScrolledAsync(page));
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 3:20");

        await BackInTranscript(page).ClickAsync();
        await CanReadOnAsync(page, 20);
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
        await Expect(Spoken(page).GetByRole(AriaRole.Link)).ToBeFocusedAsync();
        await StandIn.DoAsync(page, "move(269.5)");
        await CanReadOnAsync(page, 27);

        // Whoever scrolls back is followed again as well.
        await ScrollTranscriptAsync(page, 0);
        await Expect(BackInTranscript(page)).ToBeVisibleAsync();
        await Spoken(page).EvaluateAsync("line => { const column = line.closest('.transcript-column'); column.scrollTop += line.getBoundingClientRect().top - column.getBoundingClientRect().top - 200 }");
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
        await StandIn.DoAsync(page, "move(349.5)");
        await CanReadOnAsync(page, 35);
    }

    /// <summary>FR-020: by their shape too, and the one that is spoken can be found by a screen reader.</summary>
    [Theory]
    [EveryEngine]
    public async Task US4_S7_The_line_that_was_asked_for_and_the_one_that_is_spoken_can_be_told_apart(string engine)
    {
        var page = await OpenLongTranscriptAsync(engine, Screens.Laptop);
        await Time(KeyPoints(page), "3:20").ClickAsync();
        await IsSpokenAsync(page, 20);
        await StandIn.DoAsync(page, "pause()");

        await KeyPoints(page).Locator(".to-transcript[href='#t400']").ClickAsync();

        await Expect(await CurrentLineAsync(page)).ToContainTextAsync("seeded sentence number 40");
        await IsSpokenAsync(page, 20);
        Assert.Equal((false, true, true), await LooksAsync(20));
        Assert.Equal((true, false, false), await LooksAsync(40));
        Assert.Equal((false, false, false), await LooksAsync(41));

        await KeyPoints(page).Locator(".to-transcript[href='#t200']").ClickAsync(); // both on one line
        await Expect(page.Locator(".transcript li[aria-current]")).ToHaveCountAsync(1);
        await IsSpokenAsync(page, 20);
        Assert.Equal((true, true, true), await LooksAsync(20));

        async Task<(bool HasBar, bool HasColour, bool IsBold)> LooksAsync(int line)
        {
            var looks = await Lines(page).Nth(line).EvaluateAsync<bool[]>(
                """
                line => {
                  const plain = getComputedStyle(line.parentElement.lastElementChild)
                  const time = line.querySelector('a b')
                  return [
                    getComputedStyle(line, '::before').borderLeftWidth === '4px' && getComputedStyle(line, '::before').content !== 'none',
                    getComputedStyle(line).backgroundColor !== plain.backgroundColor,
                    time !== null && parseInt(getComputedStyle(time).fontWeight) >= 700,
                  ]
                }
                """);
            return (looks[0], looks[1], looks[2]);
        }
    }

    /// <summary>Who goes to another line with "In transcript" wants to read there, also while the video goes on.</summary>
    [Theory]
    [EveryEngine]
    public async Task US4_S7_The_line_that_was_asked_for_stays_in_sight_while_the_video_goes_on(string engine)
    {
        var page = await OpenLongTranscriptAsync(engine, Screens.Laptop);
        await Time(KeyPoints(page), "0:00").ClickAsync();
        await CanReadOnAsync(page, 0);

        await KeyPoints(page).Locator(".to-transcript[href='#t400']").ClickAsync();
        await Expect(await CurrentLineAsync(page)).ToBeInViewportAsync();
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 0:00");
        await RestsAsync(Lines(page).Nth(40));
        var place = await TranscriptScrolledAsync(page);
        await StandIn.DoAsync(page, "move(9.5)");
        await IsSpokenAsync(page, 1);
        await AWhileAsync(page);

        Assert.Equal(place, await TranscriptScrolledAsync(page));
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 0:10");
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S7_An_address_with_a_moment_marks_its_line_and_nothing_is_spoken(string engine)
    {
        var id = await SeedLongTranscriptAsync();
        var page = await OpenAsync(engine, Screens.Laptop, $"/items/{id}#t200");

        await Expect(await CurrentLineAsync(page)).ToBeInViewportAsync();
        await Expect(Spoken(page)).ToHaveCountAsync(0);
        await Expect(page.Locator(".transcript li[aria-current]")).ToHaveCountAsync(1);
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
    }

    /// <summary>FR-022: each of them follows or stands still by itself, in every layout that has both.</summary>
    [Theory]
    [EveryEngine]
    public async Task Gist_and_transcript_follow_independently_of_each_other(string engine)
    {
        StartApp();
        await App.SeedDoneItemsAsync(30, cancellationToken: Ct);
        var page = await OpenLongAsync(engine, Screens.Laptop, height: 760);
        await page.Locator(".list-column").EvaluateAsync("e => { e.scrollTop = 90 }");
        await Entries(page).Nth(2).Locator(".time").ClickAsync();
        await IsCurrentAsync(page, "1:25");
        await IsSpokenAsync(page, 8);

        // The gist stands still, the transcript goes along.
        await ScrollToAsync(page, 100_000);
        await Expect(BackInGist(page)).ToBeVisibleAsync();
        await RestsAsync(Entries(page).Last);
        var gist = await ScrolledToAsync(page);
        await StandIn.DoAsync(page, "move(204.5)");
        await IsCurrentAsync(page, "3:25");
        await CanReadOnAsync(page, 20);
        Assert.Equal(gist, await ScrolledToAsync(page));
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);

        // And the other way round.
        await BackInGist(page).ClickAsync();
        await Expect(BackInGist(page)).ToHaveCountAsync(0);
        await IsWholeAsync(page);
        await ScrollTranscriptAsync(page, 0);
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 3:20");
        await StandIn.DoAsync(page, "move(324.5)");
        await IsCurrentAsync(page, "5:25");
        await IsWholeAsync(page);
        await Expect(BackInGist(page)).ToHaveCountAsync(0);
        Assert.Equal(0, await TranscriptScrolledAsync(page));

        // Neither follows: two buttons, each with its own time and its own way.
        await StandIn.DoAsync(page, "pause()");
        await ScrollToAsync(page, 0);
        await Expect(BackInGist(page)).ToHaveTextAsync("Back to now · 5:25");
        await Expect(BackInTranscript(page)).ToHaveTextAsync("Back to now · 5:20");
        foreach (var width in new[] { 768, 2560, 1440 })
        {
            await ResizeAsync(page, width, 760);
            await Expect(BackInGist(page)).ToBeVisibleAsync();
            await Expect(BackInTranscript(page)).ToBeVisibleAsync();
        }

        await BackInTranscript(page).ClickAsync();
        await CanReadOnAsync(page, 32);
        await Expect(BackInGist(page)).ToBeVisibleAsync();
        await BackInGist(page).ClickAsync();
        await IsWholeAsync(page);
        await Expect(BackInGist(page)).ToHaveCountAsync(0);

        foreach (var width in new[] { 768, 2560, 1440 }) // and in another layout both go on
        {
            await ResizeAsync(page, width, 760);
            await CanReadOnAsync(page, 32);
            await IsWholeAsync(page);
        }

        Assert.Equal(90, await ScrolledAsync(page.Locator(".list-column")), 1d);
    }

    /// <summary>The transcript of a phone that becomes a tablet, or a window that gets wider, is a new one, and it goes along at once.</summary>
    [Theory]
    [EveryEngine]
    public async Task A_transcript_that_comes_later_goes_to_the_moment_as_well(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(700, "phone"), $"/items/{await SeedLongTranscriptAsync()}");
        await Time(KeyPoints(page), "6:40").ClickAsync();
        await IsCurrentAsync(page, "6:40");

        await ResizeAsync(page, 1440, 700);

        await CanReadOnAsync(page, 40);
        await Expect(BackInTranscript(page)).ToHaveCountAsync(0);
    }

    /// <summary>The room for the button is always there, so the end of the transcript does not move for it.</summary>
    [Theory]
    [EveryEngine(ColorScheme.Light)]
    [EveryEngine(ColorScheme.Dark)]
    public async Task The_last_line_can_be_read_above_Back_to_now(string engine, ColorScheme scheme)
    {
        var id = await SeedLongTranscriptAsync();
        var page = await OpenAsync(engine, Screens.Named(Screens.Laptop), $"/items/{id}", scheme);
        await Expect(Lines(page)).ToHaveCountAsync(360);
        await Time(KeyPoints(page), "0:00").ClickAsync();
        await CanReadOnAsync(page, 0);

        await ScrollTranscriptAsync(page, 1_000_000);
        await Expect(BackInTranscript(page)).ToBeVisibleAsync();

        var (_, bottom) = await RestsAsync(Lines(page).Last);
        Assert.True(bottom <= (await BackInTranscript(page).BoundingBoxAsync())!.Y, "The button is over the last line.");
    }
}
