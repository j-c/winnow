using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>The sign in the pill of the owner's own verdict: a check mark where it is Winnow's too, and a pencil where it is not.</summary>
public sealed class VerdictSignTests : InterfaceTest
{
    private const string Agreed = "agreed", Edited = "edited";

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    private static ILocator Line(IPage page) => Gist(page).Locator(".suggestion-line");

    private async Task<string> SeedAsync(string video, string title, string? suggested, string? own)
    {
        StartApp();
        var id = await App.SeedGistAsync(
            video, title, additions: [], verdict: suggested, reason: "The reason.", marks: suggested == "skim" ? ["K2"] : null, tags: ["rye", "bread"], cancellationToken: Ct);
        if (own is not null)
        {
            await Api.RateAsync(id, own, Ct);
        }

        return id;
    }

    /// <summary>What the pill shows, and what a screen reader is told instead of the sign.</summary>
    private static async Task ShowsAsync(ILocator place, string word, string? sign, string read)
    {
        await Expect(place.Locator(".verdict")).ToHaveTextAsync(new Regex($@"^\s*{read}\s*$"));
        await Expect(place.Locator(".pill")).ToHaveTextAsync(word);
        await Expect(place.Locator(".pill svg")).ToHaveCountAsync(sign is null ? 0 : 1);
        if (sign is null)
        {
            return;
        }

        await Expect(place.Locator(".pill svg")).ToHaveClassAsync(new Regex($@"\b{sign}\b"));
        await Expect(place.Locator(".pill svg")).ToHaveAttributeAsync("aria-hidden", "true");
        var (pill, icon) = ((await place.Locator(".pill").BoundingBoxAsync())!, (await place.Locator(".pill svg").BoundingBoxAsync())!);
        Assert.True(icon.X > pill.X + (pill.Width / 2) && icon.X + icon.Width < pill.X + pill.Width, "The sign does not stand after the word in the pill.");
        Assert.Equal(pill.Y + (pill.Height / 2), icon.Y + (icon.Height / 2), 1.5);
        Assert.InRange(pill.Height, 20, 30); // one line
        Assert.InRange((await place.GetByText("You:").BoundingBoxAsync())!.Width, 0, 1); // only for screen readers
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task It_says_in_the_list_and_on_the_gist_whether_the_owner_agreed_or_chose_another(string engine, string screen)
    {
        (string Title, string? Suggested, string? Own, string Word, string? Sign, string Read)[] all =
        [
            ("Agreed with", "skip", "skip", "Skip", Agreed, "You: Skip, as suggested"),
            ("Edited", "skim", "watch", "Watch", Edited, "You: Watch, Skim was suggested"),
            ("Never suggested", null, "skim", "Skim", Edited, "You: Skim"),
            ("Only suggested", "watch", null, "Watch", null, "Suggestion: Watch"),
        ];
        var ids = new List<string>();
        foreach (var (one, n) in all.Select((one, n) => (one, n)))
        {
            ids.Add(await SeedAsync(new string((char)('a' + n), 11), one.Title, one.Suggested, one.Own));
        }

        var page = await OpenAsync(engine, screen);
        foreach (var one in all)
        {
            await ShowsAsync(Row(page, one.Title), one.Word, one.Sign, one.Read);
        }

        foreach (var (one, id) in all.Zip(ids))
        {
            await page.GotoAsync("/items/" + id);
            await ShowsAsync(Line(page), one.Word, one.Sign, one.Read);
            await AssertNoSidewaysScrollingAsync(page);
        }
    }

    [Theory]
    [EveryEngine]
    public async Task It_follows_a_tap_and_a_new_suggestion_in_both_places(string engine)
    {
        var id = await SeedAsync("aaaaaaaaaaa", "Rye at home", "skip", null);
        var page = await OpenAsync(engine, Screens.Laptop, "/items/" + id);
        async Task BothAsync(string word, string? sign, string read)
        {
            await ShowsAsync(Line(page), word, sign, read);
            await ShowsAsync(Row(page, "Rye at home"), word, sign, read);
        }

        await BothAsync("Skip", null, "Suggestion: Skip");
        await OpenSuggestionAsync(page);
        await Button(Gist(page), "Skip").ClickAsync();
        await BothAsync("Skip", Agreed, "You: Skip, as suggested");
        await Button(Gist(page), "Watch").ClickAsync();
        await BothAsync("Watch", Edited, "You: Watch, Skip was suggested");

        App.Llm.ReturnsVerdict("watch", "The new reason.");
        await ChooseAsync(page, "Suggest again");
        await BothAsync("Watch", Agreed, "You: Watch, as suggested");

        await Button(Gist(page), "Clear (back to Watch)").ClickAsync();
        await BothAsync("Watch", null, "Suggestion: Watch");
    }
}
