using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Marked;

/// <summary>US3 on a phone: the strip is docked with the player, unless the window is too low for both and the text (FR-013).</summary>
public sealed class US3_StripOnPhoneTests : MarkedTest
{
    [Theory]
    [EveryEngine(360, 740, "docked", true)]
    [EveryEngine(360, 500, "docked", true)]
    [EveryEngine(360, 499, "docked", false)]
    [EveryEngine(360, 480, "docked", false)]
    [EveryEngine(740, 360, "beside", true)]
    [EveryEngine(740, 333, "beside", true)]
    [EveryEngine(640, 320, "beside", false)]
    [EveryEngine(320, 180, "above", true)]
    public async Task US3_S5_It_is_docked_with_the_player_where_there_is_room(string engine, int width, int height, string place, bool isThere)
    {
        var page = await OpenAsync(engine, Screens.Window(width, "phone", height), $"/items/{await SeedThreeAsync()}");
        await Expect(Strip(page)).ToHaveCountAsync(1); // with the picture it takes nothing away

        await PlayMarkedAsync(page, Three[0]);

        Assert.Equal(place, await PlaceAsync(page));
        await Expect(Strip(page)).ToHaveCountAsync(isThere ? 1 : 0);
        var (player, box, bar) = ((await Frame(page).BoundingBoxAsync())!, (await PlayerBox(page).BoundingBoxAsync())!, (await page.Locator(".bar").BoundingBoxAsync())!);
        Assert.True(player is { Width: >= 200, Height: >= 200 }, $"The player is {player.Width} × {player.Height}.");
        Assert.Equal(player.Height + (isThere ? 76 : 52), box.Height, 2d);
        if (isThere)
        {
            Assert.Equal(player.Y + player.Height, (await Strip(page).BoundingBoxAsync())!.Y, 1d);
        }

        if (place != "above")
        {
            Assert.Equal(bar.Y + bar.Height, box.Y, 1d);
            Assert.True(box.Y + box.Height <= (place == "docked" ? height * 2 / 3d : height) + 1, $"It ends at {box.Y + box.Height} of {height}.");
        }

        ILocator[] controls = [Previous(page), Next(page), WholeVideo(page), MarkedPoints(page), WatchOnYouTube(page), ClosePlayer(page)];
        foreach (var control in controls)
        {
            var at = (await control.BoundingBoxAsync())!;
            Assert.True(at.X >= 0 && at.X + at.Width <= width && at is { Width: >= 43.9f, Height: >= 43.9f }, $"A control of {at.Width} × {at.Height} stands at {at.X}.");
        }

        await AssertNoSidewaysScrollingAsync(page);
    }
}
