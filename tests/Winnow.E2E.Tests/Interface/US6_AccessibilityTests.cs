using System.Text.Json;
using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Interface;

/// <summary>SC-008: axe finds nothing against WCAG 2.2 A and AA, on any page and in any state, light and dark.</summary>
public sealed class US6_AccessibilityTests : EveryStateTest
{
    private static readonly string Axe = File.ReadAllText(Path.Combine(FindRoot(), "ui", "node_modules", "axe-core", "axe.min.js"));

    private readonly List<string> _found = [];

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Winnow.sln")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }

    /// <summary>The walk uses every function, so it also shows that the interface asks only for what is documented (FR-034, US7).</summary>
    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task No_page_and_no_state_breaks_a_rule(string engine, string screen)
    {
        var requests = new DocumentedRequests(() => Address);
        await WalkAsync(engine, Screens.Named(screen), (page, state) => CheckAsync(page, state, requests));

        string[] functions =
            ["followChanges", "listItems", "getItem", "getTranscript", "rateItem", "markWatched", "suggestAgain", "reprocessItem", "getDescription", "listRatings", "getRating", "getCheck", "startCheck", "stopCheck", "submitItem", "searchItems", "searchTags"];
        AssertNothingFound(requests, functions);
    }

    [Theory]
    [EveryEngine]
    public async Task The_strip_of_a_tablet_and_its_list_break_no_rule(string engine)
    {
        await WalkStripAsync(engine, CheckAsync);
        Assert.True(_found.Count == 0, string.Join(Environment.NewLine, _found));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task No_page_of_the_server_and_no_state_of_a_protected_copy_breaks_a_rule(string engine, string screen)
    {
        var requests = new DocumentedRequests(() => Address);
        await WalkProtectedAsync(engine, Screens.Named(screen), (page, state) => CheckAsync(page, state, requests));
        AssertNothingFound(requests, ["getSession"]);
    }

    [Theory]
    [EveryEngine]
    public async Task The_check_would_find_a_mistake(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings/system");
        await page.EvaluateAsync("document.querySelector('main p').append(Object.assign(document.createElement('button'), { id: 'nameless' })); document.querySelector('main p').style.color = '#999'");

        await CheckAsync(page, "a broken page");

        Assert.Contains(_found, f => f.Contains("button-name", StringComparison.Ordinal));
        Assert.Contains(_found, f => f.Contains("color-contrast", StringComparison.Ordinal));
    }

    /// <summary>A function that was not used means that the walk has shown too little.</summary>
    private void AssertNothingFound(DocumentedRequests requests, string[] functions)
    {
        string[] faults = [.. _found, .. requests.Wrong, .. functions.Except(requests.Used).Select(f => f + " was not used")];
        Assert.True(faults.Length == 0, string.Join(Environment.NewLine, faults));
    }

    private Task CheckAsync(IPage page, string state, DocumentedRequests requests)
    {
        requests.Watch(page);
        return CheckAsync(page, state);
    }

    private async Task CheckAsync(IPage page, string state)
    {
        if (!await page.EvaluateAsync<bool>("() => 'axe' in window"))
        {
            // Firefox crashes when this property was read, as axe does since 4.13, and Playwright then looks for a label. Winnow does not
            // use it, and without it axe reads the attribute aria-labelledby.
            await page.EvaluateAsync("() => { delete Element.prototype.ariaLabelledByElements }");
            await page.EvaluateAsync(Axe);
        }

        // Further down, a link can be half under the bar, which stays in its place. axe takes that for a link that is too small.
        await page.EvaluateAsync("() => scrollTo(0, 0)");
        foreach (var scheme in new[] { ColorScheme.Light, ColorScheme.Dark })
        {
            await page.EmulateMediaAsync(new() { ColorScheme = scheme, ReducedMotion = ReducedMotion.Reduce });
            var result = await page.EvaluateAsync<JsonElement>(
                """
                async () => {
                  const options = { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'], resultTypes: ['violations'], iframes: false } // what is in the player is YouTube's
                  const { passes, violations } = await axe.run(document, options)
                  const found = []
                  for (const { id, nodes } of violations) {
                    for (const n of nodes) {
                      // What floats over the text can cover a part of a button, until one scrolls on. In the middle nothing does.
                      if (id === 'target-size' && n.failureSummary.includes('obscured')) {
                        const target = document.querySelector(n.target[0])
                        target.scrollIntoView({ block: 'center', behavior: 'instant' })
                        const again = await axe.run(target, { ...options, runOnly: { type: 'rule', values: [id] } })
                        scrollTo(0, 0)
                        if (again.violations.length === 0 && again.passes.length > 0) continue
                      }
                      found.push(`${id}: ${n.html.slice(0, 160)} (${n.failureSummary.replaceAll('\n', ' ').slice(0, 200)})`)
                    }
                  }
                  return { rules: passes.length + violations.length, found }
                }
                """);
            Assert.True(result.GetProperty("rules").GetInt32() > 5, "axe did not look at anything");
            _found.AddRange(result.GetProperty("found").EnumerateArray().Select(f => $"{state}, {scheme}: {f.GetString()}"));
        }
    }
}
