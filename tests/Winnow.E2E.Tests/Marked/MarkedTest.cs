using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Marked;

/// <summary>
/// What the tests of the marked points share (specs/007-marked-points). No test waits for a whole part: it moves the video to just before
/// the end.
/// </summary>
public abstract class MarkedTest : PlayerTest
{
    /// <summary>A marked part of the video, in seconds, with the time of its entry as it is shown.</summary>
    protected sealed record Part(string Time, int Start, int End);

    /// <summary>The first one ends where filler begins. The other two touch, and unmarked substance in the last one does not end it.</summary>
    protected static readonly Part[] Three = [new("1:40", 100, 130), new("3:20", 200, 230), new("3:50", 230, 400)];

    /// <summary>The last entry of its gist: the part ends with the video.</summary>
    protected static readonly Part Last = new("6:40", 400, 600);

    protected static readonly Addition[] Additions =
    [
        new(100, "A look at the oven", AdditionKind.Substance), new(130, "A word from the sponsor", AdditionKind.Filler),
        new(230, "The dough on the table", AdditionKind.Substance), new(300, "A word from the baker", AdditionKind.Substance),
    ];

    /// <summary>Key points at 0:00, 3:20 and 6:40, and three marked points: 1:40, 3:20 and 3:50.</summary>
    protected Task<string> SeedThreeAsync(string video = First, string title = "Rye at home", int? durationSeconds = 600)
    {
        StartApp();
        return App.SeedGistAsync(video, title, durationSeconds: durationSeconds, additions: Additions, verdict: "skim", marks: ["A1", "K2", "A3"], cancellationToken: Ct);
    }

    /// <summary>One marked point, after which nothing comes any more.</summary>
    protected Task<string> SeedLastAsync(int? durationSeconds = 600)
    {
        StartApp();
        return App.SeedGistAsync(First, "Rye at home", durationSeconds: durationSeconds, additions: Additions, verdict: "skim", marks: ["K3"], cancellationToken: Ct);
    }

    /// <summary>A gist whose suggestion is not Skim has no marks.</summary>
    protected Task<string> SeedUnmarkedAsync(string video = Second, string title = "Whole and good", string verdict = "watch")
    {
        StartApp();
        return App.SeedGistAsync(video, title, additions: Additions, verdict: verdict, cancellationToken: Ct);
    }

    /// <summary>The second play button, by its whole name.</summary>
    protected static ILocator PlayMarked(IPage page) => page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Play the (\\d+ marked points|marked point)( ·|$)") });

    /// <summary>The switch at the player. It is there with a gist that has marked points.</summary>
    protected static ILocator Choice(IPage page) => page.GetByRole(AriaRole.Group, new() { Name = "What plays" });

    protected static ILocator WholeVideo(IPage page) => Choice(page).GetByRole(AriaRole.Button, new() { Name = "Whole video", Exact = true });

    /// <summary>Its other button, which says which one plays, or only "Marked points" while the whole video does.</summary>
    protected static ILocator MarkedPoints(IPage page) => Choice(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Marked point") });

    protected static ILocator Chosen(IPage page) => Choice(page).Locator("[aria-pressed=true]");

    protected static ILocator Next(IPage page) => Button(page, "Next marked point");

    protected static ILocator Previous(IPage page) => Button(page, "Previous marked point");

    /// <summary>Waits until the switch says that this one plays.</summary>
    protected static Task IsPartAsync(IPage page, int number, int of = 3) => Expect(Chosen(page)).ToHaveAccessibleNameAsync($"Marked point {number} of {of}");

    protected static Task IsWholeVideoAsync(IPage page) => Expect(Chosen(page)).ToHaveAccessibleNameAsync("Whole video");

    /// <summary>The strip that can be seen, under the picture or the player.</summary>
    protected static ILocator Strip(IPage page) => page.Locator(".timeline:visible");

    /// <summary>Presses the strip where this second of the ten minutes is.</summary>
    protected static async Task PressAsync(IPage page, double second)
    {
        var line = (await page.Locator(".timeline-line:visible").BoundingBoxAsync())!;
        await page.Mouse.ClickAsync((float)(line.X + (line.Width * second / 600)), line.Y + (line.Height / 2));
    }

    /// <summary>Starts the marked points, and waits until the first one plays.</summary>
    protected static async Task PlayMarkedAsync(IPage page, Part first)
    {
        await PlayMarked(page).ClickAsync();
        await BeginsAsync(page, first);
    }

    /// <summary>Moves the video to this moment as the player's own controls do, and waits until it plays there.</summary>
    protected static async Task MoveAsync(IPage page, double to)
    {
        await StandIn.DoAsync(page, string.Create(CultureInfo.InvariantCulture, $"move({to})"));
        await PlaysAsync(page, First, to);
    }

    /// <summary>Moves the video to just before the end of a part, over which it then runs by itself.</summary>
    protected static Task ToTheEndOfAsync(IPage page, Part part) => StandIn.DoAsync(page, string.Create(CultureInfo.InvariantCulture, $"move({part.End - 0.7})"));

    /// <summary>Waits until this part plays from its beginning, and its entry is the current one.</summary>
    protected static async Task BeginsAsync(IPage page, Part part)
    {
        await PlaysAsync(page, First, part.Start);
        await IsCurrentAsync(page, part.Time);
    }

    /// <summary>The player is closed, and the picture is back with both buttons.</summary>
    protected static async Task HasEndedAsync(IPage page)
    {
        await Expect(ClosePlayer(page)).ToBeHiddenAsync();
        await Expect(page.Locator(".video-screen img:visible")).ToHaveCountAsync(1);
        await Expect(PlayVideo(page)).ToBeVisibleAsync();
        await Expect(PlayMarked(page)).ToBeVisibleAsync();
        await Expect(Current(page)).ToHaveCountAsync(0);
    }

    /// <summary>The video has played something of each of these, and never a second of anything else.</summary>
    protected static async Task HasPlayedOnlyAsync(IPage page, params Part[] parts)
    {
        var played = await StandIn.PlayedAsync(page);
        var what = string.Join(", ", played.Select(stretch => string.Create(CultureInfo.InvariantCulture, $"{stretch.From:F2}–{stretch.To:F2}")));
        foreach (var part in parts)
        {
            Assert.True(played.Any(stretch => stretch.From < part.End && stretch.To > part.Start), $"Nothing of {part.Time} was played: {what}");
        }

        Assert.All(played, stretch =>
        {
            var between = stretch.To - stretch.From - parts.Sum(part => Math.Max(0, Math.Min(stretch.To, part.End) - Math.Max(stretch.From, part.Start)));
            Assert.True(between < 1, $"{between:F2} s of something else were played: {what}");
        });
        Assert.All(played, stretch => Assert.True(parts.Any(part => stretch.From > part.Start - 0.5 && stretch.From < part.End + 1), $"Something else was begun: {what}"));
    }

    /// <summary>Where Winnow has sent the player that was loaded already: <c>seekTo 200 true</c>, for example.</summary>
    protected static async Task<string[]> JumpsAsync(IPage page) => [.. (await StandIn.CommandsAsync(page)).Where(c => c.StartsWith("seekTo", StringComparison.Ordinal))];
}
