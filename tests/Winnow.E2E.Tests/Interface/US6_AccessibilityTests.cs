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

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Tablet)]
    [EveryEngine(Screens.Laptop)]
    public async Task No_page_and_no_state_breaks_a_rule(string engine, string screen)
    {
        await WalkAsync(engine, Screens.Named(screen), CheckAsync);
        Assert.True(_found.Count == 0, string.Join(Environment.NewLine, _found));
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task No_page_of_the_server_and_no_state_of_a_protected_copy_breaks_a_rule(string engine, string screen)
    {
        await WalkProtectedAsync(engine, Screens.Named(screen), CheckAsync);
        Assert.True(_found.Count == 0, string.Join(Environment.NewLine, _found));
    }

    [Theory]
    [EveryEngine]
    public async Task The_check_would_find_a_mistake(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/settings");
        await page.EvaluateAsync("document.querySelector('main p').append(Object.assign(document.createElement('button'), { id: 'nameless' })); document.querySelector('main p').style.color = '#999'");

        await CheckAsync(page, "a broken page");

        Assert.Contains(_found, f => f.Contains("button-name", StringComparison.Ordinal));
        Assert.Contains(_found, f => f.Contains("color-contrast", StringComparison.Ordinal));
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
                () => axe.run(document, {
                  runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'],
                  resultTypes: ['violations'],
                }).then(r => ({
                  rules: r.passes.length + r.violations.length,
                  found: r.violations.flatMap(v => v.nodes.map(n => `${v.id}: ${n.html.slice(0, 160)} (${n.failureSummary.replaceAll('\n', ' ').slice(0, 200)})`)),
                }))
                """);
            Assert.True(result.GetProperty("rules").GetInt32() > 5, "axe did not look at anything");
            _found.AddRange(result.GetProperty("found").EnumerateArray().Select(f => $"{state}, {scheme}: {f.GetString()}"));
        }
    }
}
