using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>What the tests of reading along share. The seeded captions have one line in every ten seconds.</summary>
public abstract class TranscriptTest : MarkedTest
{
    /// <summary>The key points of <see cref="MarkedTest.SeedThreeAsync"/>, and an hour of captions, so that the transcript is much longer than any window.</summary>
    protected Task<string> SeedLongTranscriptAsync(string video = First, string title = "Rye at home")
    {
        StartApp();
        return App.SeedGistAsync(video, title, durationSeconds: 3600, additions: Additions, verdict: "skim", marks: ["A1", "K2", "A3"], captionLines: 360, cancellationToken: Ct);
    }

    protected static ILocator Lines(IPage page) => page.Locator(".transcript li");

    /// <summary>The line that is being spoken.</summary>
    protected static ILocator Spoken(IPage page) => page.Locator(".transcript li[aria-current=true]");

    protected static ILocator TranscriptColumn(IPage page) => page.Locator(".transcript-column");

    protected static ILocator BackInTranscript(IPage page) => TranscriptColumn(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Back to now") });

    protected static ILocator BackInGist(IPage page) => Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Back to now") });

    /// <summary>Waits until exactly this line is the one that is being spoken.</summary>
    protected static async Task IsSpokenAsync(IPage page, int number)
    {
        await Expect(Spoken(page)).ToHaveCountAsync(1);
        await Expect(Spoken(page)).ToContainTextAsync(new Regex($"seeded sentence number {number}$"));
    }

    /// <summary>What can be seen of the transcript, or of the page of a phone below the player.</summary>
    protected static async Task<(double Top, double Bottom)> SeenOfTranscriptAsync(IPage page)
    {
        if (await TranscriptColumn(page).CountAsync() == 0)
        {
            return await SeenAsync(page);
        }

        var edges = await TranscriptColumn(page).EvaluateAsync<double[]>("e => [e.getBoundingClientRect().top, Math.min(innerHeight, e.getBoundingClientRect().bottom)]");
        return (edges[0], edges[1]);
    }

    /// <summary>The line that is being spoken and the three after it can be read.</summary>
    protected static async Task CanReadOnAsync(IPage page, int number)
    {
        await IsSpokenAsync(page, number);
        await RestsAsync(Spoken(page));
        var seen = await SeenOfTranscriptAsync(page);
        var (top, bottom) = ((await Lines(page).Nth(number).BoundingBoxAsync())!, (await Lines(page).Nth(number + 3).BoundingBoxAsync())!);
        Assert.True(top.Y >= seen.Top - 1 && bottom.Y + bottom.Height <= seen.Bottom + 1, $"Line {number} begins at {top.Y:F1}, the third after it ends at {bottom.Y + bottom.Height:F1}, and one sees from {seen.Top:F1} to {seen.Bottom:F1}.");
    }

    protected static async Task<bool> IsInSightAsync(IPage page, ILocator block)
    {
        var (seen, box) = (await SeenOfTranscriptAsync(page), await block.BoundingBoxAsync());
        return box is not null && box.Y + box.Height > seen.Top && box.Y < seen.Bottom;
    }

    protected static Task<int> TranscriptScrolledAsync(IPage page) => ScrolledAsync(TranscriptColumn(page));

    protected static Task ScrollTranscriptAsync(IPage page, int to) => TranscriptColumn(page).EvaluateAsync("(e, to) => { e.scrollTop = to }", to);
}
