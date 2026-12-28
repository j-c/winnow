using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US1 on a phone: the library with its older items, and deleting.</summary>
public sealed class US1_LibraryTests : InterfaceTest
{
    private static ILocator Question(IPage page) => page.GetByRole(AriaRole.Dialog);

    private static ILocator Row(IPage page, string title) => Rows(page).Filter(new() { HasText = title });

    /// <param name="row">The one in the list, or null for the open gist.</param>
    private static Task AskToDeleteAsync(IPage page, ILocator? row = null) =>
        row is null ? ChooseAsync(page, "Delete") : row.GetByRole(AriaRole.Button, new() { Name = "Delete" }).ClickAsync();

    [Theory]
    [EveryEngine]
    public async Task An_empty_library_says_what_Winnow_does(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone);

        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await Expect(page.GetByLabel("Paste a YouTube link")).ToBeVisibleAsync();

        // A new item takes the place of the sentence.
        StartApp();
        App.Captions.For("aaaaaaaaaaa", Captions());
        App.Llm.Returns(GistOutput());
        await AddAsync(page, "https://youtu.be/aaaaaaaaaaa");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(page.GetByText("Nothing here yet.")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task Older_items_follow_while_scrolling_and_each_is_there_once(string engine)
    {
        StartApp();
        await App.SeedDoneItemsAsync(120, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Phone);
        await Expect(Rows(page)).ToHaveCountAsync(50);

        foreach (var count in new[] { 100, 120 })
        {
            await Rows(page).Last.ScrollIntoViewIfNeededAsync();
            await Expect(Rows(page)).ToHaveCountAsync(count);
        }

        var titles = await Rows(page).GetByRole(AriaRole.Link).AllTextContentsAsync();
        Assert.Equal(Enumerable.Range(1, 120).Reverse().Select(n => $"Seeded video {n:D7}"), titles);
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task The_verdict_of_the_owner_stands_in_the_place_of_the_suggestion(string engine)
    {
        StartApp();
        var rated = await App.SeedGistAsync("aaaaaaaaaaa", "Rated", verdict: "watch", cancellationToken: Ct);
        await App.SeedGistAsync("bbbbbbbbbbb", "Only suggested", verdict: "skim", marks: ["K1"], cancellationToken: Ct);
        await App.SeedGistAsync("ccccccccccc", "Neither", verdict: null, cancellationToken: Ct);
        await Api.RateAsync(rated, "skip", Ct);

        var page = await OpenAsync(engine, Screens.Phone);

        await Expect(Row(page, "Only suggested")).ToContainTextAsync("Suggestion: Skim");
        await Expect(Row(page, "Rated")).ToContainTextAsync("You: Skip");
        await Expect(Row(page, "Rated")).Not.ToContainTextAsync("Suggestion:");
        await Expect(Row(page, "Neither")).Not.ToContainTextAsync("Suggestion:");
        foreach (var (row, word) in new[] { (Row(page, "Rated"), "Skip"), (Row(page, "Only suggested"), "Skim") })
        {
            var (outer, inner) = ((await row.BoundingBoxAsync())!, (await row.GetByText(word, new() { Exact = true }).BoundingBoxAsync())!);
            Assert.InRange(inner.Y, outer.Y, outer.Y + outer.Height - inner.Height);
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task The_pill_alone_is_the_suggestion_and_deleting_stands_beside_it_under_the_title(string engine, string screen)
    {
        StartApp();
        var rated = await App.SeedGistAsync("aaaaaaaaaaa", "Rated", verdict: "watch", cancellationToken: Ct);
        await App.SeedGistAsync("bbbbbbbbbbb", string.Join(' ', Enumerable.Repeat("title", 30)), verdict: "skip", closeCall: true, cancellationToken: Ct);
        await Api.RateAsync(rated, "skip", Ct);
        var page = await OpenAsync(engine, screen);
        var row = Row(page, "title title");

        // Whose verdict it is stays in words for screen readers. On the screen, the owner's own has a sign in it (VerdictSignTests).
        Assert.InRange((await row.GetByText("Suggestion:").BoundingBoxAsync())!.Width, 0, 1);
        Assert.InRange((await Row(page, "Rated").GetByText("You:").BoundingBoxAsync())!.Width, 0, 1);

        var pill = (await row.GetByText("Skip", new() { Exact = true }).BoundingBoxAsync())!;
        var bin = (await row.GetByRole(AriaRole.Button, new() { Name = "Delete" }).BoundingBoxAsync())!;
        var title = (await row.GetByRole(AriaRole.Link).BoundingBoxAsync())!;
        Assert.Equal(pill.Y + (pill.Height / 2), bin.Y + (bin.Height / 2), 3.0);
        Assert.True(bin.Y >= title.Y + title.Height, "Deleting stands beside the title.");
        Assert.True(title.X + title.Width > bin.X, "The title leaves room for deleting.");
    }

    [Theory]
    [EveryEngine(true)]
    [EveryEngine(false)]
    public async Task US1_S9_Deleting_asks_first_and_names_the_gist_and_cancelling_changes_nothing(string engine, bool inTheLibrary)
    {
        StartApp();
        await App.SeedGistAsync("bbbbbbbbbbb", "The other one", cancellationToken: Ct);
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "The one to go", cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Phone, inTheLibrary ? "/" : $"/items/{id}");
        var row = inTheLibrary ? Row(page, "The one to go") : null;

        await AskToDeleteAsync(page, row);
        await Expect(Question(page)).ToContainTextAsync("Delete “The one to go”?");
        await Expect(Question(page)).ToContainTextAsync("This removes the gist and its transcript from Winnow.");
        await Expect(Question(page).GetByRole(AriaRole.Checkbox)).ToHaveCountAsync(0);
        await Expect(Button(Question(page), "Cancel")).ToBeFocusedAsync();
        await Button(Question(page), "Cancel").ClickAsync();
        await Expect(Question(page)).ToHaveCountAsync(0);
        await AskToDeleteAsync(page, row);
        await page.Keyboard.PressAsync("Escape");
        await Expect(Question(page)).ToHaveCountAsync(0);
        Assert.Equal(2, (await Api.GetLibraryAsync(Ct)).Count);

        await AskToDeleteAsync(page, row);
        await Button(Question(page), "Delete").ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Rows(page)).ToContainTextAsync("The other one");
        Assert.Single(await Api.GetLibraryAsync(Ct));
    }

    [Theory]
    [EveryEngine(false)]
    [EveryEngine(true)]
    public async Task US1_S9_For_a_rated_gist_the_question_says_what_is_kept_and_can_forget_it_too(string engine, bool forget)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "Rated", additions: [], cancellationToken: Ct);
        await Api.RateAsync(id, "skip", Ct, words: "My words");
        var page = await OpenAsync(engine, Screens.Phone, $"/items/{id}");

        await AskToDeleteAsync(page);
        await Expect(Question(page)).ToContainTextAsync("Your rating is kept");
        await Expect(Question(page)).ToContainTextAsync("you said: Skip");
        var box = Question(page).GetByRole(AriaRole.Checkbox, new() { Name = "Forget my rating as well" });
        await Expect(box).Not.ToBeCheckedAsync();
        if (forget)
        {
            await box.CheckAsync();
        }

        await Button(Question(page), "Delete").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/");
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();

        Assert.Equal(forget ? 0 : 1, (await Api.GetRatingsAsync(Ct)).Total);
    }

    [Theory]
    [EveryEngine]
    public async Task The_question_for_a_rated_gist_is_the_same_from_the_library(string engine)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "Rated", additions: [], cancellationToken: Ct);
        await Api.RateAsync(id, "watch", Ct);
        var page = await OpenAsync(engine, Screens.Phone);

        await AskToDeleteAsync(page, Rows(page).First);

        await Expect(Question(page)).ToContainTextAsync("you said: Watch");
        await Expect(Question(page).GetByRole(AriaRole.Checkbox, new() { Name = "Forget my rating as well" })).ToBeVisibleAsync();
    }
}
