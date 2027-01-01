using System.Globalization;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>SC-003: on a large screen the other gist can be read within a second, in a library of 500.</summary>
public sealed class US2_SpeedTests : InterfaceTest
{
    [Theory(DisableParallelization = true)] // it takes the time
    [EveryEngine]
    public async Task SC003_Ten_gists_in_a_row_are_each_there_within_a_second_and_the_list_has_not_moved(string engine)
    {
        StartApp();
        await App.SeedDoneItemsAsync(490, cancellationToken: Ct);
        for (var i = 1; i <= 10; i++)
        {
            await App.SeedGistAsync($"video{i:D6}", $"Gist number {i:D2}", additions: [], captionLines: i == 5 ? 5000 : 300, cancellationToken: Ct);
        }

        var page = await OpenAsync(engine, Screens.Laptop);
        await Expect(Rows(page).First).ToContainTextAsync("Gist number 10");
        var list = page.Locator(".list-column");
        await list.EvaluateAsync("e => { e.scrollTop = 30; }");

        for (var i = 10; i >= 1; i--)
        {
            // Measured in the page, from the click until the text of the other gist has been drawn.
            var took = await Rows(page).Filter(new() { HasText = $"Gist number {i:D2}" }).GetByRole(AriaRole.Link).EvaluateAsync<double>(
                """
                (link, tldr) => new Promise(resolve => {
                  const start = performance.now()
                  const look = () => document.querySelector('.gist-column')?.innerText.includes(tldr)
                    ? resolve(performance.now() - start)
                    : requestAnimationFrame(look)
                  link.click()
                  look()
                })
                """,
                $"TL;DR of Gist number {i:D2}.");
            TestContext.Current.TestOutputHelper?.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{i}: {took:F0} ms"));
            Assert.True(took < 1000, $"Gist number {i} took {took:F0} ms.");
            if (i == 5)
            {
                await Expect(page.Locator(".transcript li")).ToHaveCountAsync(5000); // the next one has all of it to clear away
            }
        }

        Assert.Equal(30, await list.EvaluateAsync<int>("e => Math.round(e.scrollTop)"));
        Assert.Single(page.Context.Pages);
    }
}
