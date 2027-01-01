using System.Diagnostics;
using Microsoft.Playwright;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>SC-006: three hours of automatic captions, in 8,000 lines.</summary>
public sealed class US4_SpeedTests : TranscriptTest
{
    private const int Count = 8_000;

    [Theory(DisableParallelization = true)] // it takes the time
    [EveryEngine]
    public async Task US4_In_three_hours_of_captions_the_right_line_is_there_within_a_second_and_the_page_still_answers(string engine)
    {
        Player.Length = Count * 10;
        StartApp();
        var id = await App.SeedGistAsync(First, "A long day", durationSeconds: Count * 10, additions: Additions, verdict: "skim", marks: ["A1"], captionLines: Count, cancellationToken: Ct);
        var page = await OpenGistAsync(engine, Screens.Laptop, id);
        await UntilAsync(() => page.EvaluateAsync<bool>($"document.querySelectorAll('.transcript li').length === {Count}"), "all lines were drawn");
        var without = await AnswersAsync(page);

        await PlayVideo(page).ClickAsync();
        await PlaysAsync(page, First, 0);
        foreach (var line in new[] { 7_000, 7_001, 12 })
        {
            await StandIn.DoAsync(page, $"move({(line * 10) + 1})");
            var since = Stopwatch.StartNew();
            await UntilAsync(() => page.EvaluateAsync<bool>($"document.querySelector('.transcript li[aria-current=true]')?.textContent.endsWith('number {line}') ?? false"), $"line {line} was the current one");
            Assert.True(since.Elapsed.TotalSeconds < 1, $"Line {line} was the current one only after {since.Elapsed.TotalSeconds:F1} s.");
        }

        await StandIn.DoAsync(page, "speed(8)"); // another line in almost every second
        var with = await AnswersAsync(page);

        Assert.True(with - without <= 100, $"A press is answered after {with:F0} ms while the transcript follows, and after {without:F0} ms without a video.");
    }

    /// <summary>A press long before all lines are drawn leads to one that is not there yet.</summary>
    [Theory]
    [EveryEngine]
    public async Task US4_A_line_that_is_not_drawn_yet_is_drawn_for_it(string engine)
    {
        Player.Length = Count * 10;
        StartApp();
        var id = await App.SeedGistAsync(First, "A long day", durationSeconds: Count * 10, additions: [new((Count - 100) * 10, "The very end", Core.Gists.AdditionKind.Substance)], verdict: "skim", marks: ["A1"], captionLines: Count, cancellationToken: Ct);
        var page = await OpenAsync(engine, Screens.Laptop);
        await page.AddInitScriptAsync("window.requestAnimationFrame = (then) => setTimeout(() => then(performance.now()), 250)"); // so that drawing takes long
        await page.GotoAsync($"/items/{id}");

        await Time(KeyPoints(page), "21:56:40").ClickAsync();

        await UntilAsync(() => page.EvaluateAsync<bool>($"document.querySelector('.transcript li[aria-current=true]')?.textContent.endsWith('number {Count - 100}') ?? false"), "the line was the current one");
        await UntilAsync(
            () => page.EvaluateAsync<bool>("() => { const line = document.querySelector('.transcript li[aria-current=true]').getBoundingClientRect(); return line.top >= 0 && line.bottom <= innerHeight }"),
            "the line was in sight");
    }

    /// <summary>The median of ten presses, from the press until the browser has drawn what it changes, in milliseconds.</summary>
    private static async Task<double> AnswersAsync(IPage page)
    {
        var times = await page.EvaluateAsync<double[]>(
            """
            async () => {
              const button = [...document.querySelectorAll('.fold-button')].find((one) => one.textContent.includes('About this gist'))
              const times = []
              for (let n = 0; n < 10; n++) {
                await new Promise((done) => setTimeout(done, 130))
                const [since, before] = [performance.now(), button.ariaExpanded ?? button.getAttribute('aria-expanded')]
                button.click()
                do await new Promise((done) => requestAnimationFrame(() => setTimeout(done)))
                while (button.getAttribute('aria-expanded') === before)
                times.push(performance.now() - since)
              }
              return times.sort((one, other) => one - other)
            }
            """);
        return (times[4] + times[5]) / 2;
    }
}
