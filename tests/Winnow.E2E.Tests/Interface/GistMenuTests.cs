using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>The three dots at the top of a gist, and what they open (specs/004-interface-rearchitecture/contracts/ui.md, "The menu").</summary>
public sealed class GistMenuTests : InterfaceTest
{
    private static readonly string[] All = ["Suggest again", "Reprocess", "Delete"];

    private async Task<IPage> OpenGistAsync(string engine, Screen screen, string channel = "The Bakery")
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "Rye at home", channel, 725, additions: [], cancellationToken: Ct);
        var page = await OpenAsync(engine, screen, "/items/" + id);
        await Expect(SuggestionButton(page)).ToBeVisibleAsync();
        return page;
    }

    private Task<IPage> OpenGistAsync(string engine, string screen, string channel = "The Bakery") => OpenGistAsync(engine, Screens.Named(screen), channel);

    private static ILocator Choices(IPage page) => Gist(page).GetByRole(AriaRole.Menuitem);

    private static async Task<LocatorBoundingBoxResult> BoxAsync(ILocator of) => (await of.BoundingBoxAsync())!;

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    [EveryEngine(Screens.Wide)]
    public async Task It_stands_at_the_right_end_of_the_line_with_the_channel_and_opens_whole_in_sight(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen);
        var (line, dots, panel) = (await BoxAsync(Gist(page).Locator(".gist-by > p")), await BoxAsync(Dots(page)), await BoxAsync(Gist(page).Locator(".suggestion")));

        await Expect(Gist(page).Locator(".gist-by > p")).ToHaveTextAsync("The Bakery · 12:05");
        Assert.Equal(line.Y + (line.Height / 2), dots.Y + (dots.Height / 2), 1.0);
        Assert.True(dots.Width >= 44 && dots.Height >= 44, $"It is only {dots.Width} × {dots.Height}.");
        Assert.InRange(dots.X + dots.Width, panel.X + panel.Width, panel.X + panel.Width + 15); // the dots themselves end where the panel does
        Assert.True(dots.Y + dots.Height <= panel.Y, "It reaches into the panel.");
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(Button(Gist(page), "Delete")).ToHaveCountAsync(0); // and nowhere else

        await Dots(page).ClickAsync();
        await Expect(Choices(page)).ToHaveTextAsync(All);
        await Expect(Dots(page)).ToHaveAttributeAsync("aria-expanded", "true");
        for (var n = 0; n < All.Length; n++)
        {
            await Expect(Choices(page).Nth(n)).ToBeInViewportAsync(new() { Ratio = 1 });
            var box = await BoxAsync(Choices(page).Nth(n));
            Assert.True(box.Width >= 44 && box.Height >= 44, $"{All[n]} is only {box.Width} × {box.Height}.");
            var isOnTop = await Choices(page).Nth(n).EvaluateAsync<bool>("e => { const b = e.getBoundingClientRect(); return e.contains(document.elementFromPoint(b.left + b.width / 2, b.top + b.height / 2)) }");
            Assert.True(isOnTop, $"Something lies over {All[n]}.");
        }

        Assert.Equal(panel.Y, (await BoxAsync(Gist(page).Locator(".suggestion"))).Y); // it lies over the gist and moves nothing
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task Beside_a_long_channel_name_it_keeps_its_place_in_the_first_line(string engine)
    {
        var page = await OpenGistAsync(engine, new Screen("narrow", 320, 640, "phone"), string.Join(' ', Enumerable.Repeat("The Bakery at the Corner", 5)));
        var (name, dots) = (await BoxAsync(Gist(page).Locator(".gist-by > p")), await BoxAsync(Dots(page)));

        Assert.True(name.Height > 40, "The name fits into one line.");
        Assert.Equal(name.Y + 12, dots.Y + (dots.Height / 2), 1.0);
        Assert.True(name.X + name.Width <= dots.X, "The name runs into it.");
        await Dots(page).ClickAsync();
        await Expect(Choices(page).Last).ToBeInViewportAsync(new() { Ratio = 1 });
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task It_works_with_the_keys_of_a_menu(string engine)
    {
        var page = await OpenGistAsync(engine, Screens.Laptop);
        async Task PressAsync(string key, string focused)
        {
            await page.Keyboard.PressAsync(key);
            await Expect(Choice(page, focused)).ToBeFocusedAsync();
        }

        await Dots(page).FocusAsync();
        await PressAsync("Enter", "Suggest again");
        await PressAsync("ArrowDown", "Reprocess");
        await PressAsync("ArrowDown", "Delete");
        await PressAsync("ArrowDown", "Suggest again");
        await PressAsync("ArrowUp", "Delete");
        await PressAsync("Home", "Suggest again");
        await PressAsync("End", "Delete");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Expect(Dots(page)).ToHaveAttributeAsync("aria-expanded", "false");

        await PressAsync("ArrowDown", "Suggest again");
        await page.Keyboard.PressAsync("Escape");
        await PressAsync("ArrowUp", "Delete");
        await page.Keyboard.PressAsync("Escape");
        await PressAsync("Space", "Suggest again");

        // Tab goes on from the dots, in both directions.
        await page.Keyboard.PressAsync("Tab");
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(SuggestionButton(page)).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Dots(page)).ToBeFocusedAsync();
        await PressAsync("Enter", "Suggest again");
        await page.Keyboard.PressAsync("Shift+Tab");
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(Gist(page).GetByRole(AriaRole.Link, new() { Name = "The Bakery" })).ToBeFocusedAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task It_closes_with_its_button_and_with_a_press_anywhere_else(string engine, string screen)
    {
        var page = await OpenGistAsync(engine, screen);

        await Dots(page).ClickAsync();
        await Expect(Choices(page)).ToHaveCountAsync(3);
        await Dots(page).ClickAsync();
        await Expect(Choices(page)).ToHaveCountAsync(0);

        await Dots(page).ClickAsync();
        await Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 }).ClickAsync();
        await Expect(Choices(page)).ToHaveCountAsync(0);

        await Dots(page).ClickAsync();
        await SuggestionButton(page).ClickAsync(new() { Position = new() { X = 5, Y = 5 }, Force = true });
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_video_that_failed_can_be_deleted(string engine)
    {
        App.Captions.For("aaaaaaaaaaa", CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language."));
        var id = await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        var page = await OpenAsync(engine, Screens.Phone, "/items/" + id);
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Name = "Couldn't make a gist" })).ToBeVisibleAsync();

        await Dots(page).ClickAsync();
        await Expect(Choices(page)).ToHaveTextAsync(["Reprocess", "Delete"]);
        await Choice(page, "Delete").ClickAsync();
        await Button(page.GetByRole(AriaRole.Dialog), "Delete").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
    }

    [Theory]
    [EveryEngine]
    public async Task A_video_that_failed_can_be_processed_again_whatever_the_reason_was(string engine)
    {
        var isUpdated = false;
        using var gate = new ManualResetEventSlim(false);
        App.Captions.For("aaaaaaaaaaa", () =>
        {
            if (!Volatile.Read(ref isUpdated))
            {
                return CaptionResult.Failed(FailureCode.NoCaptions, "This video has no captions in its own language.");
            }

            gate.Wait(TimeSpan.FromSeconds(30));
            return Captions("Found after all");
        });
        App.Llm.Returns(GistOutput());
        var id = await Api.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();
        var page = await OpenAsync(engine, Screens.Phone, "/items/" + id);
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Name = "Couldn't make a gist" })).ToBeVisibleAsync();
        await Expect(Button(Gist(page), "Retry")).ToHaveCountAsync(0); // it is not a failure that passes by itself

        Volatile.Write(ref isUpdated, true);
        await ChooseAsync(page, "Reprocess");
        await Expect(Gist(page)).ToContainTextAsync("Reading the captions…");
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Dots(page).ClickAsync();
        await Expect(Choices(page)).ToHaveTextAsync(["Delete"]); // nothing to do again while it is being made
        await page.Keyboard.PressAsync("Escape");

        gate.Set();
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Found after all");
        await Expect(Gist(page)).ToContainTextAsync("Suggestion: Watch");
        await Expect(Gist(page)).Not.ToContainTextAsync("Couldn't make a gist");
    }

    [Theory]
    [EveryEngine]
    public async Task What_was_chosen_is_answered_under_the_line_and_said_politely(string engine)
    {
        using var gate = new ManualResetEventSlim(false);
        var page = await OpenGistAsync(engine, Screens.Phone);
        App.Llm.ReturnsVerdictAfter(gate, "watch", "The new reason.");

        await ChooseAsync(page, "Suggest again");
        await Expect(Choices(page)).ToHaveCountAsync(0);
        await Expect(Dots(page)).ToBeFocusedAsync();
        await Expect(Gist(page).GetByText("Making a new suggestion…")).ToBeInViewportAsync();
        await Expect(Messages(page)).ToHaveTextAsync("Making a new suggestion.");
        gate.Set();
        await Expect(Messages(page)).ToHaveTextAsync("The new suggestion is there.");
        await Expect(Gist(page).Locator(".suggestion-line")).ToContainTextAsync(new Regex("Suggestion: Watch"));
    }
}
