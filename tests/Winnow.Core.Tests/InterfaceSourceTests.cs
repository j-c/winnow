using System.Text.Json;
using System.Text.RegularExpressions;
using Winnow.TestSupport;
using YamlDotNet.Serialization;

namespace Winnow.Core.Tests;

/// <summary>
/// The rules for the folder of the web interface (spec 004, research R2, R4 and R14): where its packages come from, how new versions are
/// held back, and what its code never does. They stand in for a linter.
/// </summary>
public sealed partial class InterfaceSourceTests
{
    private const int DaysToWait = 7;
    private static readonly string Folder = Path.Combine(RepoPaths.Root, "ui");

    public static TheoryData<string, string> Forbidden => new()
    {
        { "v-html", "text from a video would become part of the page" },
        { "innerHTML", "text from a video would become part of the page" },
        { "outerHTML", "text from a video would become part of the page" },
        { "insertAdjacentHTML", "text from a video would become part of the page" },
        { "document.write", "text from a video would become part of the page" },
        { "localStorage", "nothing is written to the browser's storage" },
        { "sessionStorage", "nothing is written to the browser's storage" },
        { "indexedDB", "nothing is written to the browser's storage" },
        { "document.cookie", "nothing is written to the browser's storage" },
    };

    private static IEnumerable<(string Path, string Text)> OwnFiles()
    {
        var files = new[] { "src", "public" }.Select(d => Path.Combine(Folder, d)).Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories))
            .Append(Path.Combine(Folder, "index.html"))
            .Where(f => !f.EndsWith("schema.d.ts", StringComparison.Ordinal)) // made from openapi.yaml, only types
            .Where(f => !f.EndsWith(".png", StringComparison.Ordinal));
        return files.Select(f => (Path.GetRelativePath(RepoPaths.Root, f), File.ReadAllText(f)));
    }

    private static Dictionary<string, string> NpmSettings() =>
        File.ReadAllLines(Path.Combine(Folder, ".npmrc")).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] is not ('#' or ';'))
            .Select(l => l.Split('=', 2)).ToDictionary(l => l[0].Trim(), l => l[1].Trim(), StringComparer.Ordinal);

    [Fact]
    public void Every_package_comes_from_the_npm_registry_with_a_checksum()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "package-lock.json")));
        var packages = file.RootElement.GetProperty("packages").EnumerateObject().Where(p => p.Name.Length > 0).ToList(); // "" is Winnow itself

        Assert.NotEmpty(packages);
        Assert.All(packages, p =>
        {
            Assert.StartsWith("https://registry.npmjs.org/", p.Value.GetProperty("resolved").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("sha512-", p.Value.GetProperty("integrity").GetString(), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Packages_are_named_with_one_exact_version()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "package.json")));

        Assert.All(
            new[] { "dependencies", "devDependencies" }.SelectMany(k => file.RootElement.GetProperty(k).EnumerateObject()),
            p => Assert.Matches(@"^\d+\.\d+\.\d+$", p.Value.GetString()));
    }

    [Fact]
    public void New_versions_wait_a_week_and_no_package_runs_code_while_it_is_installed()
    {
        var settings = NpmSettings();

        Assert.Equal(DaysToWait.ToString(System.Globalization.CultureInfo.InvariantCulture), settings["min-release-age"]);
        Assert.Equal("true", settings["ignore-scripts"]);
        Assert.DoesNotContain(settings.Keys, k => k.Contains("_auth", StringComparison.OrdinalIgnoreCase) || k.Contains("registry", StringComparison.Ordinal));
    }

    [Fact]
    public void Dependabot_waits_as_long_and_has_no_group_that_could_skip_the_wait()
    {
        var file = new DeserializerBuilder().Build().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(RepoPaths.Root, ".github", "dependabot.yml")));
        var updates = Assert.IsType<List<object>>(file["updates"]).Cast<Dictionary<object, object>>().ToList();
        var npm = Assert.Single(updates, u => Equals(u["package-ecosystem"], "npm"));

        Assert.Equal("/ui", npm["directory"]);
        Assert.Equal("monthly", ((Dictionary<object, object>)npm["schedule"])["interval"]);
        Assert.Equal(DaysToWait.ToString(System.Globalization.CultureInfo.InvariantCulture), ((Dictionary<object, object>)npm["cooldown"])["default-days"]);
        Assert.All(updates, u => Assert.DoesNotContain("groups", u.Keys));
    }

    [Fact]
    public void Dependabot_leaves_out_nothing_but_new_major_versions_of_TypeScript()
    {
        var file = new DeserializerBuilder().Build().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(RepoPaths.Root, ".github", "dependabot.yml")));
        var updates = Assert.IsType<List<object>>(file["updates"]).Cast<Dictionary<object, object>>();
        var ignored = updates.Where(u => u.ContainsKey("ignore")).SelectMany(u => (List<object>)u["ignore"]).Cast<Dictionary<object, object>>();

        var rule = Assert.Single(ignored);
        Assert.Equal("typescript", rule["dependency-name"]);
        Assert.Equal(["version-update:semver-major"], (List<object>)rule["update-types"]);
    }

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void The_interface_never_uses(string word, string because)
    {
        var offenders = OwnFiles().Where(f => f.Text.Contains(word, StringComparison.OrdinalIgnoreCase)).Select(f => f.Path)
            .Where(path => (path, word) != ("ui/src/library/search.ts", "sessionStorage")) // a search is no text that waits to be saved (009 FR-017)
            .ToList();

        Assert.True(offenders.Count == 0, $"{word} is not used, or {because}: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void The_interface_names_no_other_server()
    {
        var offenders = OwnFiles().SelectMany(f => OtherServer().Matches(f.Text).Select(m => $"{f.Path}: {m.Value}"))
            .Where(o => !o.Contains("//www.w3.org/", StringComparison.Ordinal)) // the names of SVG and the like, which are never loaded
            .Where(o => o != "ui/src/player/youtube.ts: https://www.youtube-nocookie.com"); // YouTube's player in a frame (006 FR-032)

        Assert.Empty(offenders);
    }

    [Fact]
    public void The_interface_has_the_colours_of_the_design()
    {
        var design = Path.Combine(RepoPaths.Root, "docs", "design", "interface-redesign");
        var used = Colours(File.ReadAllText(Path.Combine(Folder, "public", "css", "tokens.css")));
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(design, "tokens.json")));
        var data = file.RootElement.GetProperty("tokens").EnumerateObject()
            .ToDictionary(t => t.Name, t => (t.Value.GetProperty("light").GetString()!, t.Value.GetProperty("dark").GetString()!), StringComparer.Ordinal);

        Assert.True(used.Count >= 16);
        Assert.Equal(Colours(File.ReadAllText(Path.Combine(design, "tokens.css"))), used);
        Assert.Equal(data, used);
    }

    /// <summary>The light and the dark value of each token; one value counts for both, and one that names another token has that one's.</summary>
    private static Dictionary<string, (string Light, string Dark)> Colours(string css)
    {
        var written = Token().Matches(css).ToDictionary(m => m.Groups["name"].Value, m => m.Groups["value"].Value.Trim(), StringComparer.Ordinal);
        return written.ToDictionary(t => t.Key, t => Values(t.Value), StringComparer.Ordinal);

        (string, string) Values(string value) =>
            value.StartsWith("var(--wn-", StringComparison.Ordinal) ? Values(written[value[9..^1]])
            : value.StartsWith("light-dark(", StringComparison.Ordinal) && value[11..^1].Split(',', StringSplitOptions.TrimEntries) is [var light, var dark] ? (light, dark)
            : (value, value);
    }

    [GeneratedRegex(@"^\s*--wn-(?<name>[a-z-]+):(?<value>[^;]+);", RegexOptions.Multiline)]
    private static partial Regex Token();

    [GeneratedRegex(@"(?:\bhttps?:|\bwss?:|[""'(`=])//[a-z0-9$][^\s""'`)>]*", RegexOptions.IgnoreCase)]
    private static partial Regex OtherServer();
}
