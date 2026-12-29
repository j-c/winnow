using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Marked;

/// <summary>FR-017: what stands under the video moves nothing around it, and all of it fits, also into the narrowest window.</summary>
public sealed class SamePlaceTests : MarkedTest
{
    private static readonly string[] Around = [".bar", ".list-column", ".gist-column", ".video-column", ".transcript-column", ".gist h1", ".moment"];

    /// <summary>What is in the transcript goes along with the video (FR-021), but stays where it is when that plays from the beginning.</summary>
    private static readonly string[] InTranscript = [".transcript-column h2", ".transcript li"];

    [Theory]
    [EveryEngine(768, true)]
    [EveryEngine(820, true)]
    [EveryEngine(1014, true)]
    [EveryEngine(1440, true)]
    [EveryEngine(1920, true)]
    [EveryEngine(3440, true)]
    [EveryEngine(768, false)]
    [EveryEngine(1440, false)]
    [EveryEngine(3440, false)]
    public async Task In_columns_nothing_moves_whatever_plays(string engine, int width, bool hasMarks)
    {
        var id = await (hasMarks ? SeedThreeAsync() : SeedUnmarkedAsync(First));
        var page = await OpenAsync(engine, new Screen($"window of {width}", width, 900, string.Empty, ScreenWidth: Math.Max(width, 1920), ScreenHeight: 1440), $"/items/{id}");
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60);
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        string[] still = hasMarks ? Around : [.. Around, .. InTranscript];
        var before = await PlacesAsync(page, still);
        var picture = await ScreenAsync();

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        await IsTheSameAsync("while the whole video plays");

        if (hasMarks)
        {
            await MarkedPoints(page).ClickAsync();
            await BeginsAsync(page, Three[0]);
            await IsTheSameAsync("while the marked points play");
            await Next(page).ClickAsync();
            await BeginsAsync(page, Three[1]);
            await IsTheSameAsync("in the next one");
            await WholeVideo(page).ClickAsync();
            await IsWholeVideoAsync(page);
            await IsTheSameAsync("after the switch back");
            await ClosePlayer(page).ClickAsync();
            await PlayMarkedAsync(page, Three[0]);
            await IsTheSameAsync("from the second button");
        }

        await ClosePlayer(page).ClickAsync();
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await IsTheSameAsync("closed again");

        async Task IsTheSameAsync(string when)
        {
            Assert.Equal((when, string.Join('\n', before)), (when, string.Join('\n', await PlacesAsync(page, still))));
            Assert.Equal((when, picture), (when, await ScreenAsync()));
            await AssertNoSidewaysScrollingAsync(page);
        }

        Task<string> ScreenAsync() => page.Locator(".video-screen:visible").EvaluateAsync<string>("e => { const b = e.getBoundingClientRect(); return [b.left, b.top, b.width, b.height].map(Math.round).join(' ') }");
    }

    /// <summary>
    /// The letters as they are, and so wide as in a font that needs 15% more room than most. That is a width of its own and not one more on top
    /// of the font that is there, which can be a wide one already.
    /// </summary>
    private static readonly bool[] Letters = [false, true];

    private static Task SetLettersAsync(IPage page, bool areWide) => page.EvaluateAsync(
        """
        areWide => {
          document.adoptedStyleSheets = []
          if (!areWide) return
          const words = document.createElement('span')
          words.textContent = 'Watch on YouTube'
          words.style.cssText = 'position: absolute; visibility: hidden; white-space: nowrap; font-size: 0.875rem'
          document.body.append(words)
          const apart = Math.max(0, (133 - words.getBoundingClientRect().width) / words.textContent.length)
          words.remove()
          const sheet = new CSSStyleSheet()
          sheet.replaceSync(`.video-row * { letter-spacing: ${apart}px }`)
          document.adoptedStyleSheets = [sheet]
        }
        """,
        areWide);

    /// <summary>Every control is whole, large enough for a finger, and stands beside the one before. Letters differ from phone to phone.</summary>
    [Theory]
    [EveryEngine(320, 740)]
    [EveryEngine(360, 740)]
    [EveryEngine(379, 740)]
    [EveryEngine(380, 740)]
    [EveryEngine(393, 740)]
    [EveryEngine(440, 956)]
    [EveryEngine(740, 360)]
    [EveryEngine(640, 320)]
    [EveryEngine(320, 180)]
    public async Task On_a_phone_all_of_it_fits_into_one_row(string engine, int width, int height)
    {
        var page = await OpenAsync(engine, Screens.Window(width, "phone", height), $"/items/{await SeedThreeAsync()}");
        await PlayMarkedAsync(page, Three[0]);
        await IsPartAsync(page, 1);

        foreach (var letters in Letters)
        {
            await SetLettersAsync(page, letters);
            foreach (var isMarked in new[] { true, false })
            {
                await (isMarked ? MarkedPoints(page) : WholeVideo(page)).ClickAsync();
                await (isMarked ? IsPartAsync(page, 1) : IsWholeVideoAsync(page));
                ILocator[] controls = [.. isMarked ? new[] { Previous(page), Next(page) } : [], WholeVideo(page), MarkedPoints(page), WatchOnYouTube(page), ClosePlayer(page)];
                await FitAsync(page, controls, width, height);
            }

            await MarkedPoints(page).ClickAsync();
        }

        // Nothing but the player is over the player, and a third of the window is left for the text.
        var (frame, choice) = ((await Frame(page).BoundingBoxAsync())!, (await Choice(page).BoundingBoxAsync())!);
        Assert.True(choice.Y >= frame.Y + frame.Height, "The row stands over the player.");
        if (await PlaceAsync(page) == "docked")
        {
            Assert.True((await RestsAsync(PlayerBox(page))).Bottom <= height * 2 / 3d + 1, "There is less than a third left for the text.");
        }
    }

    /// <summary>How far what can be seen in a button is from its edges. Where there is little room, browsers take it from the margin.</summary>
    private const string Spare =
        """
        button => {
          const seen = [...button.querySelectorAll('svg')].map((sign) => sign.getBoundingClientRect())
          const texts = document.createTreeWalker(button, NodeFilter.SHOW_TEXT)
          while (texts.nextNode()) {
            if (texts.currentNode.parentElement.getBoundingClientRect().width <= 1) continue // only for screen readers
            const words = document.createRange()
            words.selectNodeContents(texts.currentNode)
            seen.push(words.getBoundingClientRect())
          }
          const box = button.getBoundingClientRect()
          return Math.min(...seen.filter((part) => part.width > 0).flatMap((part) => [part.left - box.left, box.right - part.right]))
        }
        """;

    private static async Task FitAsync(IPage page, ILocator[] controls, int width, int height)
    {
        var (end, tops) = (0d, new HashSet<double>());
        foreach (var control in controls)
        {
            var box = (await control.BoundingBoxAsync())!;
            var name = await control.EvaluateAsync<string>("e => e.ariaLabel ?? e.textContent");
            Assert.True(box is { Width: >= 43.9f, Height: >= 43.9f }, $"\"{name}\" is {box.Width} × {box.Height}.");
            Assert.True(box.X >= end - 1.1, $"\"{name}\" begins at {box.X}, and the one before ends at {end}.");
            Assert.True(box.X + box.Width <= width + 0.1, $"\"{name}\" ends at {box.X + box.Width} of {width}.");
            Assert.True(await control.EvaluateAsync<double>(Spare) >= 2, $"\"{name}\" does not hold its words.");
            tops.Add(Math.Round(box.Y + (box.Height / 2)));
            end = box.X + box.Width;
        }

        Assert.True(tops.Count == 1, $"They stand in more than one row: {string.Join(", ", tops)}.");
        await AssertNoSidewaysScrollingAsync(page);
        if (await PlaceAsync(page) != "above")
        {
            Assert.True((await PlayerBox(page).BoundingBoxAsync())!.Y + (await PlayerBox(page).BoundingBoxAsync())!.Height <= height + 1, "The row is not in sight.");
        }
    }

    [Theory]
    [EveryEngine(320)]
    [EveryEngine(360)]
    [EveryEngine(393)]
    public async Task On_a_phone_the_longest_numbers_fit_too(string engine, int width)
    {
        var page = await OpenAsync(engine, Screens.Window(width, "phone", 740), $"/items/{await SeedLongAsync()}");
        await PlayMarked(page).ClickAsync();
        await IsPartAsync(page, 1, 12);
        await Time(KeyPoints(page), "6:45").ClickAsync();
        await IsPartAsync(page, 10, 12);

        foreach (var letters in Letters)
        {
            await SetLettersAsync(page, letters);
            await FitAsync(page, [Previous(page), Next(page), WholeVideo(page), MarkedPoints(page), WatchOnYouTube(page), ClosePlayer(page)], width, 740);
        }
    }

    [Theory]
    [EveryEngine(320, true)]
    [EveryEngine(360, true)]
    [EveryEngine(393, false)]
    public async Task On_a_phone_the_link_is_a_sign_only_where_the_word_has_no_room(string engine, int width, bool isSign)
    {
        var page = await OpenAsync(engine, Screens.Window(width, "phone"), $"/items/{await SeedThreeAsync()}");
        await PlayMarkedAsync(page, Three[0]);

        await Expect(WatchOnYouTube(page)).ToHaveAccessibleNameAsync("Watch on YouTube");
        var word = (await WatchOnYouTube(page).GetByText("YouTube").Last.BoundingBoxAsync())!.Width;
        Assert.True(isSign ? word <= 1 : word > 30, $"{word} px of the word can be seen.");
        await Expect(WatchOnYouTube(page).Locator("svg")).ToHaveCountAsync(1);
        await Expect(WatchOnYouTube(page).Locator("svg:visible")).ToHaveCountAsync(isSign ? 1 : 0);
    }

    /// <summary>Closed and open, with the longest words and with wider letters. Only a narrow column needs two rows.</summary>
    [Theory]
    [EveryEngine(768, 2, null)] // so narrow that some words are left out in both rows
    [EveryEngine(1012, 2, true)]
    [EveryEngine(1014, 1, false)]
    [EveryEngine(1280, 1, false)]
    [EveryEngine(1440, 1, false)]
    [EveryEngine(1600, 1, false)]
    [EveryEngine(1602, 1, true)]
    [EveryEngine(1920, 1, true)]
    public async Task In_a_column_all_of_it_stands_in_one_row_if_there_is_room(string engine, int width, int rows, bool? hasAllWords)
    {
        var page = await OpenAsync(engine, Screens.Window(width, width < 1280 ? "tablet" : "desktop"), $"/items/{await SeedLongAsync()}");
        await Expect(PlayMarked(page)).ToBeVisibleAsync(); // the whole gist is there
        await Expect(page.Locator(".transcript li")).Not.ToHaveCountAsync(0);
        foreach (var letters in Letters)
        {
            await SetLettersAsync(page, letters);
            await StandAsync([PlayVideo(page), PlayMarked(page)], [WatchOnYouTube(page)]);
            await IsReadAsync(PlayMarked(page), "Play the", hasAllWords);

            await PlayMarked(page).ClickAsync();
            await IsPartAsync(page, 1, 12);
            await Time(KeyPoints(page), "6:45").ClickAsync();
            await IsPartAsync(page, 10, 12);
            await StandAsync([Previous(page), Next(page), WholeVideo(page), MarkedPoints(page)], [WatchOnYouTube(page), ClosePlayer(page)]);
            await IsReadAsync(MarkedPoints(page), "Marked point", hasAllWords);
            await IsReadAsync(WholeVideo(page), "video", hasAllWords is null ? null : true);

            await WholeVideo(page).ClickAsync();
            await IsWholeVideoAsync(page);
            await StandAsync([WholeVideo(page), MarkedPoints(page)], [WatchOnYouTube(page), ClosePlayer(page)]);
            await IsReadAsync(MarkedPoints(page), "points", hasAllWords is null ? null : true);

            await ClosePlayer(page).ClickAsync();
            await Expect(PlayVideo(page)).ToBeVisibleAsync();
        }

        async Task StandAsync(ILocator[] left, ILocator[] right)
        {
            await IsReadAsync(WatchOnYouTube(page), "Watch on", hasAllWords);
            await Expect(WatchOnYouTube(page)).ToHaveAccessibleNameAsync("Watch on YouTube");
            if (rows == 1)
            {
                await FitAsync(page, [.. left, .. right], width, 900);
                return;
            }

            await FitAsync(page, left, width, 900);
            await FitAsync(page, right, width, 900);
            Assert.Equal((await left[0].BoundingBoxAsync())!.Y + 52, (await right[0].BoundingBoxAsync())!.Y, 1d);
        }
    }

    /// <summary>Whether these words of a button can be seen. If not, they are there for screen readers. Null where it does not matter.</summary>
    private static async Task IsReadAsync(ILocator button, string words, bool? canBeSeen)
    {
        var width = (await button.GetByText(words).Last.BoundingBoxAsync())!.Width;
        Assert.True(canBeSeen is not { } seen || (seen ? width > 30 : width <= 1), $"{width} px of \"{words}\" can be seen.");
    }

    /// <summary>
    /// The hint is needed only until the first video plays, and then there is nothing to switch yet. In a narrow column the place of the switch
    /// stays empty, so that nothing below it moves.
    /// </summary>
    [Theory]
    [EveryEngine(320, "phone")]
    [EveryEngine(440, "phone")]
    [EveryEngine(768, "tablet")]
    [EveryEngine(1280, "desktop")]
    [EveryEngine(1920, "desktop")]
    public async Task The_hint_takes_the_place_of_the_switch(string engine, int width, string layout)
    {
        Player.Block = "told";
        var page = await OpenAsync(engine, Screens.Window(width, layout), $"/items/{await SeedThreeAsync()}");
        await PlayMarked(page).ClickAsync();

        var hint = page.GetByText("Press play in the player.");
        await Expect(hint).ToBeVisibleAsync();
        await Expect(Choice(page)).ToBeHiddenAsync();
        await Expect(Next(page)).ToBeHiddenAsync();
        await Expect(Previous(page)).ToBeHiddenAsync();
        await FitAsync(page, [WatchOnYouTube(page), ClosePlayer(page)], width, 900);
        var (words, link) = ((await hint.BoundingBoxAsync())!, (await WatchOnYouTube(page).BoundingBoxAsync())!);
        Assert.True(words.X + words.Width <= link.X, "The hint goes on under the button.");
        Assert.True(words.Height <= 52, "The hint does not fit into its row.");
        var height = (await PlayerBox(page).BoundingBoxAsync())!.Height;

        await page.FrameLocator("iframe").GetByRole(AriaRole.Button, new() { Name = "Play" }).ClickAsync();
        await BeginsAsync(page, Three[0]);
        await Expect(Choice(page)).ToBeVisibleAsync();
        await Expect(hint).ToHaveCountAsync(0);
        Assert.Equal(height, (await PlayerBox(page).BoundingBoxAsync())!.Height);
    }
}
