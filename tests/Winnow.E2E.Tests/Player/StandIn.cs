using System.Collections.Concurrent;
using System.Text.Json;
using System.Web;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Player;

/// <summary>
/// Takes the place of YouTube's player, which no test may need: a page that speaks the messages recorded from the real one
/// (specs/006-video-player/contracts/player.md). It runs in real time from the moment asked for, and does what the test says.
/// </summary>
public sealed class StandIn
{
    public const string Server = "https://www.youtube-nocookie.com";

    private static readonly string Page = File.ReadAllText(Path.Combine(RepoPaths.Root, "tests", "Winnow.E2E.Tests", "Player", "stand-in.html"));

    private readonly ConcurrentQueue<Uri> _loads = new();
    private readonly ConcurrentDictionary<string, int> _refused = new(StringComparer.Ordinal);

    /// <summary>The address of each time that it was loaded.</summary>
    public IReadOnlyList<Uri> Loads => [.. _loads];

    /// <summary>It is loaded and never says a word.</summary>
    public bool IsSilent { get; set; }

    /// <summary>The browser does not let it start until one presses in it: <c>told</c> when it says so, <c>untold</c> when it does not.</summary>
    public string? Block { get; set; }

    /// <summary>It says that it plays, and nothing goes on, as while an advertisement runs.</summary>
    public bool StandsStill { get; set; }

    /// <summary>How long every video is, in seconds.</summary>
    public int Length { get; set; } = 600;

    /// <summary>Nothing of it can be loaded, as when something in the browser blocks YouTube.</summary>
    public bool IsUnreachable { get; set; }

    /// <summary>YouTube does not play this video on other pages, with one of its numbers for that; or, with another number, not at all.</summary>
    public void Refuses(string video, int number = 150) => _refused[video] = number;

    /// <summary>From now on it can be played.</summary>
    public void Allows(string video) => _refused.TryRemove(video, out _);

    public Task AnswerAsync(IRoute route)
    {
        _loads.Enqueue(new Uri(route.Request.Url));
        if (IsUnreachable)
        {
            return route.AbortAsync();
        }

        var told = JsonSerializer.Serialize(
            new { silent = IsSilent, block = Block, standsStill = StandsStill, length = Length, refuse = _refused },
            new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
        return route.FulfillAsync(new RouteFulfillOptions { ContentType = "text/html; charset=utf-8", Body = Page.Replace("/*told*/{}/*told*/", told, StringComparison.Ordinal) });
    }

    public static IFrame? FrameIn(IPage page) => page.Frames.SingleOrDefault(f => f.Url.StartsWith(Server, StringComparison.Ordinal));

    /// <summary>The setting in the address that it was loaded with last.</summary>
    public string? Setting(string name) => HttpUtility.ParseQueryString(_loads.Last().Query)[name];

    /// <summary>Does something as the player's own controls would, for example <c>pause()</c> or <c>move(70)</c>.</summary>
    public static Task DoAsync(IPage page, string what) => Frame(page).EvaluateAsync($"() => {{ standIn.{what} }}");

    public static Task<double> TimeAsync(IPage page) => Frame(page).EvaluateAsync<double>("() => standIn.now()");

    /// <summary>Null while it is still loading: its frame has the address some time before its script runs.</summary>
    public static Task<int?> StateAsync(IPage page) =>
        Frame(page).EvaluateAsync<int?>("() => typeof standIn === 'undefined' ? null : standIn.about().playerState");

    public static Task<string> VideoAsync(IPage page) => Frame(page).EvaluateAsync<string>("() => standIn.about().videoData.video_id");

    /// <summary>What Winnow told it to do, without what it asked to be told: <c>seekTo 70 true</c>, for example.</summary>
    public static async Task<string[]> CommandsAsync(IPage page) => await Frame(page).EvaluateAsync<string[]>(
        "() => standIn.commands.map(c => c.map(part => typeof part === 'object' ? Object.values(part).join(' ') : part).join(' '))");

    private static IFrame Frame(IPage page) => FrameIn(page) ?? throw new InvalidOperationException("There is no player on the page.");
}
