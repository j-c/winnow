using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>SC-002 as the owner sees it: in a library of 2,000 gists, from the last letter or press to the rows on the screen.</summary>
public sealed class SpeedTests : SearchTest
{
    /// <summary>
    /// Takes the time of the last letter or press, and of the picture in which the expected number stands above its rows. The number and the
    /// rows change together.
    /// </summary>
    private const string Watch =
        """
        expected => {
          window.took = undefined
          let from
          const start = () => { from = performance.now() }
          const list = document.querySelector('.list-column')
          for (const type of ['input', 'click']) list.addEventListener(type, start, { capture: true, once: true })
          const observer = new MutationObserver(() => {
            if (from === undefined || list.querySelector('.search-set p')?.textContent !== expected || !list.querySelector('.row')) return
            observer.disconnect()
            requestAnimationFrame(() => { window.took = performance.now() - from })
          })
          observer.observe(list, { childList: true, subtree: true, characterData: true, attributes: true })
        }
        """;

    [Theory(DisableParallelization = true)] // it takes the time
    [EveryEngine]
    public async Task SC002_Of_20_searches_at_least_19_show_their_results_within_a_second(string engine)
    {
        await StoreAsync(InventedLibrary.Make(InventedLibrary.Large));
        await Api.SearchAsync(new { words = "bread" }, Ct); // when Winnow starts, it reads the library before anybody searches
        var page = await OpenSearchAsync(engine, Screens.Laptop);
        List<(string What, double Took)> times = [];

        async Task MeasureAsync(string what, object asked, Func<Task> act)
        {
            var found = (await Api.SearchAsync(asked, Ct)).Found;
            var (count, end) = found.Exact == 0 ? (found.Similar, " with a similar spelling") : (found.Exact, "");
            Assert.True(count > 1, $"{what} is no search to measure: it finds {count}.");
            await page.EvaluateAsync(Watch, FormattableString.Invariant($"{count:N0} gists{end}"));
            await act();
            await UntilAsync(() => page.EvaluateAsync<bool>("window.took !== undefined"), $"the page showed {count} gists for {what}");
            times.Add((what, await page.EvaluateAsync<double>("window.took")));
        }

        async Task ClearAsync()
        {
            await Button(Region(page), "Clear").ClickAsync();
            await Expect(Region(page).Locator(".search-set")).ToHaveCountAsync(0);
        }

        foreach (var words in new[] { "s", "bread", "bbc", "creme brulee", "smorrebrod winter", "料理", "in", "beginners glaciers", "glaicer", "tempreature", "craft measure", "part 19" })
        {
            await MeasureAsync(words, new { words }, () => Field(page).FillAsync(words));
            await ClearAsync();
        }

        await FiltersButton(page).ClickAsync();
        foreach (var verdict in new[] { "Watch", "Skim", "Skip" })
        {
            await MeasureAsync(verdict, new { verdicts = new[] { verdict.ToLowerInvariant() } }, () => Verdict(page, verdict).ClickAsync());
            await ClearAsync();
        }

        foreach (var tag in new[] { "food", "craft", "science" })
        {
            await MeasureAsync(tag, new { tags = new[] { tag } }, () => Offered(page, tag).ClickAsync());
            await ClearAsync();
        }

        // One after the other, with the tags open, whose numbers change too
        await MeasureAsync("water, then", new { words = "water" }, () => Field(page).FillAsync("water"));
        await MeasureAsync("skim as well", new { words = "water", verdicts = new[] { "skim" } }, () => Verdict(page, "Skim").ClickAsync());

        Assert.Equal(20, times.Count);
        var slow = times.Where(t => t.Took > 1000).ToList();
        Assert.True(slow.Count <= 1, "Too slow: " + string.Join(", ", slow.Select(s => $"{s.Took:F0} ms for {s.What}")));
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join(", ", times.Select(t => $"{t.What}: {t.Took:F0} ms")));
    }
}
