using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Interface;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Tags;

/// <summary>What the tests of the line under the title have in common (specs/005-gist-tags/contracts/ui.md).</summary>
public abstract class TagsTest : InterfaceTest
{
    protected const string Video = "aaaaaaaaaaa";

    /// <summary>Invented, and short enough for every layout to show as many as it may.</summary>
    protected static readonly string[] Five = ["rye", "sourdough", "bread", "ovens", "baking"];

    protected async Task<string> SeedAsync(string[]? tags = null, string? verdict = "skip", bool closeCall = false, string title = "Rye at home")
    {
        StartApp();
        return await App.SeedGistAsync(
            Video, title, "The Bakery", additions: [new(100, "A look at the oven", AdditionKind.Substance)], verdict: verdict, reason: "The reason.", closeCall: closeCall,
            tags: tags ?? Five, audience: "People who bake.", cancellationToken: Ct);
    }

    protected async Task<IPage> OpenGistAsync(string engine, Screen screen, string id)
    {
        var page = await OpenAsync(engine, screen, $"/items/{id}");
        await Expect(Gist(page).GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
        await MarkPageAsync(page);
        return page;
    }

    protected Task<IPage> OpenGistAsync(string engine, string screen, string id) => OpenGistAsync(engine, Screens.Named(screen), id);

    protected static ILocator Suggestion(IPage page) => Gist(page).GetByRole(AriaRole.Region, new() { Name = "Suggestion" });

    protected static ILocator Line(IPage page) => Gist(page).Locator(".suggestion-line");

    protected static ILocator Tags(IPage page) => Suggestion(page).GetByRole(AriaRole.List, new() { Name = "Tags" });

    /// <summary>Waits until the closed line shows these, with the number of the others.</summary>
    protected static Task ShowsAsync(IPage page, string[] tags, int more) => Expect(Tags(page).GetByRole(AriaRole.Listitem)).ToHaveTextAsync(
        [.. tags.Select(t => new Regex($"^{Regex.Escape(t)}$")), .. more == 0 ? Array.Empty<Regex>() : [new($@"^\s*\+{more}\s*{more} more tags?\s*$")]]);

    /// <summary>Where everything in the line stands: the verdict and what belongs to it, the tags, and the number of the others.</summary>
    protected static Task<float[][]> PlacesAsync(IPage page, string what = ".suggestion-words > :not(ul), .suggestion-words li") => page.EvaluateAsync<float[][]>(
        "what => [...document.querySelectorAll(what)].map(e => { const b = e.getBoundingClientRect(); return [b.left, b.top, b.right, b.bottom] })", what);

    /// <summary>How many rows these stand in: a row begins where something is wholly below what was before.</summary>
    protected static int Rows(float[][] places) => places.Where((place, n) => n == 0 || place[1] >= places[n - 1][3] - 1).Count();
}
