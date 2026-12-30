using Microsoft.Playwright;

namespace Winnow.E2E.Tests;

/// <summary>A screen that the tests open pages on. <paramref name="Touch"/> is for phones and tablets.</summary>
/// <param name="ScreenWidth">The width of the whole screen, when the window does not fill it.</param>
public sealed record Screen(string Name, int Width, int Height, string Layout, bool Touch = false, int? ScreenWidth = null, int? ScreenHeight = null)
{
    public BrowserNewContextOptions Options(string engine, ColorScheme scheme = ColorScheme.Light) => new()
    {
        ViewportSize = new ViewportSize { Width = Width, Height = Height },
        ScreenSize = new ScreenSize { Width = ScreenWidth ?? Width, Height = ScreenHeight ?? Height },
        HasTouch = Touch,
        IsMobile = Touch && engine != Browsers.Firefox, // Firefox has no phone emulation
        ColorScheme = scheme,
    };

    public override string ToString() => Name;
}

/// <summary>The screens of FR-010 and SC-002, by name, so that a test's name says which one it ran on.</summary>
public static class Screens
{
    public const string Phone = "phone";
    public const string PhoneOnItsSide = "phone on its side";
    public const string LargePhone = "large phone";
    public const string LargePhoneOnItsSide = "large phone on its side";
    public const string Tablet = "tablet";
    public const string TabletOnItsSide = "tablet on its side";
    public const string Laptop = "laptop";
    public const string Wide = "21:9";

    /// <summary>What Chrome on Android calls itself. Only there is Winnow an app to install (008 FR-030).</summary>
    public const string Android = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143 Mobile Safari/537.36";

    /// <summary>One screen for each layout.</summary>
    public static readonly string[] OfEachLayout = [Phone, Tablet, Laptop, Wide];

    private static readonly Dictionary<string, Screen> ByName = new Screen[]
    {
        new(Phone, 360, 740, "phone", Touch: true),
        new(PhoneOnItsSide, 740, 360, "phone", Touch: true),
        new(LargePhone, 440, 956, "phone", Touch: true),
        new(LargePhoneOnItsSide, 956, 440, "phone", Touch: true),
        new(Tablet, 820, 1180, "tablet", Touch: true),
        new(TabletOnItsSide, 1180, 820, "tablet", Touch: true),
        new(Laptop, 1440, 900, "desktop"),
        new(Wide, 3440, 1440, "wide"),
    }.ToDictionary(s => s.Name, StringComparer.Ordinal);

    public static Screen Named(string name) => ByName[name];

    /// <summary>A window of this width on a large screen.</summary>
    public static Screen Window(int width, string layout, int height = 900) =>
        new($"window of {width}", width, height, layout, ScreenWidth: Math.Max(width, 1920), ScreenHeight: Math.Max(height, 1080));
}
