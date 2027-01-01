using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Taste;
using Winnow.E2E.Tests.Interface;

namespace Winnow.E2E.Tests.Settings;

/// <summary>Spec 010, US1: the settings in groups, a list of them on a phone and beside the open group elsewhere.</summary>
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
        await Expect(page.Locator(".settings-list-title")).ToHaveTextAsync(["Your taste", "Adding videos"]);
        await Expect(page.Locator(".settings-list li")).ToHaveTextAsync(
        [
            new Regex("Your description, your ratings, and whether they help$"),
            new Regex("The button for Edge and Chrome, and the share menu of Android$"),
        ]);
        await Expect(Groups(page)).ToHaveCountAsync(0); // the list is the page
        Assert.True((await Row(page, "Your taste").BoundingBoxAsync())!.Height >= 60, "A row is too low to press.");
        await AssertNoSidewaysScrollingAsync(page);

        await Row(page, "Adding videos").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/adding");
        await Expect(page).ToHaveTitleAsync("W · Adding videos");
        await Expect(Heading(page)).ToHaveTextAsync("Adding videos");
        await Expect(Heading(page)).ToBeFocusedAsync();
        await Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Winnow" })).ToBeVisibleAsync(); // the library stays one press away
        await AssertNoSidewaysScrollingAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "All settings" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await Row(page, "Your taste").ClickAsync();
        await Expect(Heading(page)).ToHaveTextAsync("Your taste");
        await page.EvaluateAsync("history.back()");
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await Expect(Heading(page)).ToHaveTextAsync("Settings");
    }

    [Theory]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task US1_S3_S4_On_a_larger_screen_the_groups_stand_beside_the_first_and_one_press_moves_between_them(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(page).ToHaveTitleAsync("W · Your taste");
        await Expect(Heading(page)).ToHaveTextAsync("Your taste");
        await Expect(Groups(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Your taste", "Adding videos"]);
        await Expect(Groups(page).GetByRole(AriaRole.Link, new() { Name = "Your taste" })).ToHaveAttributeAsync("aria-current", "page");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "All settings" })).ToHaveCountAsync(0);
        var list = (await Groups(page).BoundingBoxAsync())!;
        var group = (await page.GetByRole(AriaRole.Main).BoundingBoxAsync())!;
        Assert.True(list.X + list.Width <= group.X, "The list of groups is not beside the group.");
        await AssertNoSidewaysScrollingAsync(page);

        var adding = Groups(page).GetByRole(AriaRole.Link, new() { Name = "Adding videos" });
        await adding.FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await Expect(page).ToHaveURLAsync(Address + "/settings/adding");
        await Expect(page).ToHaveTitleAsync("W · Adding videos");
        await Expect(Heading(page)).ToHaveTextAsync("Adding videos");
        await Expect(adding).ToHaveAttributeAsync("aria-current", "page");
        await Expect(adding).ToBeFocusedAsync(); // for the next choice, and the heading is said (FR-003)
        await Expect(Messages(page)).ToHaveTextAsync("Adding videos");

        await Groups(page).GetByRole(AriaRole.Link, new() { Name = "Your taste" }).ClickAsync(); // and with a press
        await Expect(Heading(page)).ToHaveTextAsync("Your taste");
        await adding.ClickAsync();

        // The list stays in view while a long group scrolls.
        await page.EvaluateAsync("document.scrollingElement.scrollTo(0, 1e6)");
        await Expect(adding).ToBeInViewportAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone, "/settings/taste", "Your taste")]
    [EveryEngine(Screens.Phone, "/settings/adding", "Adding videos")]
    [EveryEngine(Screens.Laptop, "/settings/adding", "Adding videos")]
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
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/taste");
        await Description(page).FillAsync("Half a thought");
        var adding = Groups(page).GetByRole(AriaRole.Link, new() { Name = "Adding videos" });

        await adding.ClickAsync();
        await Button(LeaveQuestion(page), "Stay").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(Description(page)).ToHaveValueAsync("Half a thought");

        await adding.ClickAsync();
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/adding");
        await Groups(page).GetByRole(AriaRole.Link, new() { Name = "Your taste" }).ClickAsync();
        await Expect(Description(page)).ToHaveValueAsync(TasteText.Default);
    }

    [Theory]
    [EveryEngine]
    public async Task A_phone_window_that_grows_opens_the_first_group_beside_the_list_and_one_that_shrinks_keeps_its_group(string engine)
    {
        var page = await OpenAsync(engine, Screens.Window(700, "phone"), "/settings");
        await Expect(Heading(page)).ToHaveTextAsync("Settings");

        await page.SetViewportSizeAsync(1440, 900);
        await Expect(page).ToHaveURLAsync(Address + "/settings/taste");
        await Expect(Groups(page)).ToBeVisibleAsync();
        await Expect(Heading(page)).ToHaveTextAsync("Your taste");

        await page.SetViewportSizeAsync(700, 900);
        await Expect(Groups(page)).ToHaveCountAsync(0);
        await Expect(Heading(page)).ToHaveTextAsync("Your taste");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = "All settings" })).ToBeVisibleAsync();
    }
}
