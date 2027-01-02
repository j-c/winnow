using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Taste;
using Winnow.E2E.Tests.Interface;

namespace Winnow.E2E.Tests.Settings;

/// <summary>Spec 010, US1: the settings in groups, a list of them on a phone and tabs above the open group elsewhere.</summary>
public sealed class US1_GroupsTests : InterfaceTest
{
    private static ILocator Heading(IPage page) => page.GetByRole(AriaRole.Heading, new() { Level = 1 });

    private static ILocator Groups(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Settings" });

    private static ILocator Row(IPage page, string title) => page.Locator(".settings-home").GetByRole(AriaRole.Link, new() { NameRegex = new Regex($"^{title}") });

    [Theory]
    [EveryEngine]
    public async Task US1_S1_S2_On_a_phone_the_settings_start_with_the_groups_and_each_opens_as_its_own_page(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await Expect(page).ToHaveTitleAsync("W · Settings");
        await Expect(Heading(page)).ToHaveTextAsync("Settings");
        await Expect(page.Locator(".settings-list-title")).ToHaveTextAsync(["System", "Ratings", "Integrations"]);
        await Expect(page.Locator(".settings-list li")).ToHaveTextAsync(
        [
            new Regex("Your taste, whether it helps, and the export$"),
            new Regex("Everything you rated, to correct or remove$"),
            new Regex("Adding videos from Edge, Chrome and the share menu of Android$"),
        ]);
        await Expect(Groups(page)).ToHaveCountAsync(0); // the list is the page
        Assert.True((await Row(page, "System").BoundingBoxAsync())!.Height >= 60, "A row is too low to press.");
        await AssertNoSidewaysScrollingAsync(page);

        await Row(page, "Integrations").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/integrations");
        await Expect(page).ToHaveTitleAsync("W · Integrations");
        await Expect(Heading(page)).ToHaveTextAsync("Integrations");
        await Expect(Heading(page)).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" })).ToBeVisibleAsync(); // the library stays one press away
        await AssertNoSidewaysScrollingAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "All settings" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await Row(page, "Ratings").ClickAsync();
        await Expect(Heading(page)).ToHaveTextAsync("Ratings");
        await page.EvaluateAsync("history.back()");
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await Expect(Heading(page)).ToHaveTextAsync("Settings");
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S3_S4_On_a_larger_screen_the_groups_are_tabs_above_the_first_and_one_press_moves_between_them(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/settings/system");
        await Expect(page).ToHaveTitleAsync("W · System");
        await Expect(Heading(page)).ToHaveTextAsync("System"); // for screen readers; the tabs show it
        await Expect(Groups(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["System", "Ratings", "Integrations"]);
        await Expect(Groups(page).GetByRole(AriaRole.Link, new() { Name = "System" })).ToHaveAttributeAsync("aria-current", "page");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "All settings" })).ToHaveCountAsync(0);
        var tabs = (await Groups(page).BoundingBoxAsync())!;
        var first = (await page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Heading, new() { Level = 2 }).First.BoundingBoxAsync())!;
        Assert.True(tabs.Y + tabs.Height <= first.Y, "The tabs are not above the group.");
        foreach (var tab in await Groups(page).GetByRole(AriaRole.Link).AllAsync())
        {
            Assert.True((await tab.BoundingBoxAsync())!.Height >= 44, "A tab is too low to press.");
        }
        await AssertNoSidewaysScrollingAsync(page);

        var integrations = Groups(page).GetByRole(AriaRole.Link, new() { Name = "Integrations" });
        await integrations.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address + "/settings/integrations");
        await Expect(page).ToHaveTitleAsync("W · Integrations");
        await Expect(Heading(page)).ToHaveTextAsync("Integrations");
        await Expect(integrations).ToHaveAttributeAsync("aria-current", "page");
        await Expect(integrations).ToBeFocusedAsync(); // for the next choice, and the heading is said (FR-003)
        await Expect(Messages(page)).ToHaveTextAsync("Integrations");

        await Groups(page).GetByRole(AriaRole.Link, new() { Name = "Ratings" }).ClickAsync(); // and with a press
        await Expect(Heading(page)).ToHaveTextAsync("Ratings");
    }

    [Theory]
    [EveryEngine]
    public async Task The_tabs_and_the_page_stay_where_they_are_from_a_short_group_to_a_long_one(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(1440, "desktop", height: 2400), "/settings/system"); // System fits, Integrations not
        var integrations = Groups(page).GetByRole(AriaRole.Link, new() { Name = "Integrations" });
        var tab = (await integrations.BoundingBoxAsync())!.X;
        var main = (await page.GetByRole(AriaRole.Main).BoundingBoxAsync())!.X;

        await integrations.ClickAsync();
        await Expect(Heading(page)).ToHaveTextAsync("Integrations");
        await page.SetViewportSizeAsync(1440, 600);

        Assert.True(Math.Abs(tab - (await integrations.BoundingBoxAsync())!.X) < 0.5, "The tabs moved sideways.");
        Assert.True(Math.Abs(main - (await page.GetByRole(AriaRole.Main).BoundingBoxAsync())!.X) < 0.5, "The group moved sideways.");
    }

    [Theory]
    [EveryEngine(Screens.Phone, "/settings/system", "System")]
    [EveryEngine(Screens.Phone, "/settings/ratings", "Ratings")]
    [EveryEngine(Screens.Laptop, "/settings/integrations", "Integrations")]
    public async Task US1_S5_A_group_opens_again_after_reloading_and_in_a_new_tab(string engine, string screen, string path, string title)
    {
        var page = await OpenAsync(engine, screen, path);
        await Expect(Heading(page)).ToHaveTextAsync(title);

        await page.ReloadAsync();
        await Expect(Heading(page)).ToHaveTextAsync(title);

        var tab = await OpenAsync(page.Context, path);
        await Expect(Heading(tab)).ToHaveTextAsync(title);
        await Expect(tab).ToHaveTitleAsync($"W · {title}");
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S6_An_address_of_no_group_is_no_page(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen, "/settings/nothing");

        await Expect(Heading(page)).ToHaveTextAsync("There is no such page");
        await Expect(page).ToHaveTitleAsync("W · There is no such page");
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S7_Going_to_another_group_asks_about_words_that_are_not_saved(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/system");
        await Description(page).FillAsync("Half a thought");
        var integrations = Groups(page).GetByRole(AriaRole.Link, new() { Name = "Integrations" });

        await integrations.ClickAsync();
        await Button(LeaveQuestion(page), "Stay").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/system");
        await Expect(Description(page)).ToHaveValueAsync("Half a thought");

        await integrations.ClickAsync();
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/integrations");
        await Groups(page).GetByRole(AriaRole.Link, new() { Name = "System" }).ClickAsync();
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
    }

    [Theory]
    [EveryEngine]
    public async Task A_phone_window_that_grows_opens_the_first_group_under_the_tabs_and_one_that_shrinks_keeps_its_group(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(700, "phone"), "/settings");
        await Expect(Heading(page)).ToHaveTextAsync("Settings");

        await page.SetViewportSizeAsync(1440, 900);
        await Expect(page).ToHaveURLAsync(Address + "/settings/system");
        await Expect(Groups(page)).ToBeVisibleAsync();
        await Expect(Heading(page)).ToHaveTextAsync("System");

        await page.SetViewportSizeAsync(700, 900);
        await Expect(Groups(page)).ToHaveCountAsync(0);
        await Expect(Heading(page)).ToHaveTextAsync("System");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "All settings" })).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_old_address_of_the_ratings_opens_them_in_the_settings(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen, "/taste/ratings");

        await Expect(page).ToHaveURLAsync(Address + "/settings/ratings");
        await Expect(Heading(page)).ToHaveTextAsync("Ratings");
        await Expect(page).ToHaveTitleAsync("W · Ratings");
    }
}
