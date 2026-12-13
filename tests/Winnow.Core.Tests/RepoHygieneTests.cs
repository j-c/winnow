using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Winnow.TestSupport;

namespace Winnow.Core.Tests;

/// <summary>
/// The repository is public (constitution): no addresses or host names from a real environment. Files that are tracked, or
/// new and not ignored (so a problem is caught before it is committed), may mention
/// documentation addresses, <c>example.*</c> names and well-known public services, nothing else.
/// </summary>
public sealed partial class RepoHygieneTests
{
    private static readonly string[] AllowedHostSuffixes =
    [
        "example", "example.com", "example.org", "example.net", "example.internal", "invalid", "localhost",
        "youtube.com", "youtube-nocookie.com", "youtu.be", "ytimg.com", "googlevideo.com",
        "api.openai.com", "openrouter.ai", "api.anthropic.com", "anthropic.com", "claude.com", "claude.ai",
        "github.com", "githubusercontent.com", "ghcr.io", "nuget.org", "npmjs.org",
        "amazonaws.com", "api.aws", "microsoft.com", "asp.net", "aka.ms", "xunit.net", "json-schema.org", "w3.org", "yaml.org", "spec.openapis.org", "spec.commonmark.org",
        "datatracker.ietf.org", "rfc-editor.org", "docker.com", "traefik.io", "specify.dev", "keepachangelog.com", "semver.org",
        "htmx.org", "unpkg.com", "jsdelivr.net", "playwright.dev", "mozilla.org", "wikipedia.org",
    ];

    private static readonly (IPNetwork Network, string Name)[] DocumentationRanges =
    [
        (IPNetwork.Parse("192.0.2.0/24"), "TEST-NET-1"),
        (IPNetwork.Parse("198.51.100.0/24"), "TEST-NET-2"),
        (IPNetwork.Parse("203.0.113.0/24"), "TEST-NET-3"),
        (IPNetwork.Parse("127.0.0.0/8"), "loopback"),
    ];

    private static IEnumerable<(string Path, string Text)> TrackedTextFiles()
    {
        var start = new ProcessStartInfo("git", "ls-files -z --cached --others --exclude-standard") { WorkingDirectory = RepoPaths.Root, RedirectStandardOutput = true, UseShellExecute = false };
        using var git = Process.Start(start)!;
        var listing = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.Equal(0, git.ExitCode);

        foreach (var relative in listing.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var normalized = relative.Replace('\\', '/');
            if (normalized.StartsWith("tests/Fixtures/", StringComparison.Ordinal) || normalized.EndsWith("package-lock.json", StringComparison.Ordinal))
            {
                continue;
            }

            var path = Path.Combine(RepoPaths.Root, relative);
            if (!File.Exists(path))
            {
                continue; // deleted in the working tree
            }

            var bytes = File.ReadAllBytes(path);
            if (Array.IndexOf(bytes, (byte)0) >= 0)
            {
                continue; // binary
            }

            yield return (normalized, Encoding.UTF8.GetString(bytes));
        }
    }

    [GeneratedRegex(@"(?<![\d.])(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?:/(\d{1,2}))?(?![\d.]*\d)")]
    private static partial Regex Ipv4();

    [GeneratedRegex(@"https?://(?:[^/\s""'<>@]*@)?([A-Za-z0-9][A-Za-z0-9.-]*)", RegexOptions.IgnoreCase)]
    private static partial Regex UrlHost();

    /// <summary>A CIDR such as 10.0.0.0/8 names a range, not a machine, so it reveals nothing about an environment.</summary>
    private static bool IsNetworkRange(IPAddress address, int prefix)
    {
        var bytes = address.GetAddressBytes();
        var value = (uint)((bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]);
        var hostBits = 32 - prefix;
        return hostBits >= 0 && (hostBits == 32 || (value & ((1u << hostBits) - 1)) == 0);
    }

    [Fact]
    public void No_tracked_file_contains_an_ip_address_outside_the_documentation_ranges()
    {
        var offenders = new List<string>();
        foreach (var (path, text) in TrackedTextFiles())
        {
            foreach (Match match in Ipv4().Matches(text))
            {
                var octets = Enumerable.Range(1, 4).Select(i => int.Parse(match.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (octets.Any(o => o > 255))
                {
                    continue; // a version number such as 10.0.100.1000, not an address
                }

                var address = IPAddress.Parse($"{octets[0]}.{octets[1]}.{octets[2]}.{octets[3]}");
                var allowed = address.Equals(IPAddress.Any)
                    || DocumentationRanges.Any(r => r.Network.Contains(address))
                    || (match.Groups[5].Success && IsNetworkRange(address, int.Parse(match.Groups[5].Value, System.Globalization.CultureInfo.InvariantCulture)));
                if (!allowed)
                {
                    offenders.Add($"{path}: {match.Value}");
                }
            }
        }

        Assert.True(offenders.Count == 0, "Addresses that may belong to a real environment:\n" + string.Join('\n', offenders.Distinct()));
    }

    [Fact]
    public void No_tracked_file_links_to_a_host_other_than_the_examples_and_well_known_public_services()
    {
        var offenders = new List<string>();
        foreach (var (path, text) in TrackedTextFiles())
        {
            foreach (Match match in UrlHost().Matches(text))
            {
                var host = match.Groups[1].Value.TrimEnd('.').ToLowerInvariant();
                // A name with no dot (a service name such as "ollama") is not an address anyone can reach from outside.
                if (IPAddress.TryParse(host, out var literal) && (IPAddress.IsLoopback(literal) || DocumentationRanges.Any(r => r.Network.Contains(literal))))
                {
                    continue; // a loopback or documentation address; other literal addresses are caught by the address check
                }

                if (host.Contains('.') && !AllowedHostSuffixes.Any(s => host == s || host.EndsWith("." + s, StringComparison.Ordinal)))
                {
                    offenders.Add($"{path}: {host}");
                }
            }
        }

        Assert.True(offenders.Count == 0, "Hosts that are neither examples nor well-known public services:\n" + string.Join('\n', offenders.Distinct()));
    }

    [Fact]
    public void Committed_captions_come_only_from_creative_commons_videos_that_are_credited()
    {
        var credits = File.ReadAllText(Path.Combine(RepoPaths.Root, "tests", "Fixtures", "ATTRIBUTION.md"));
        var tracks = Directory.GetFiles(RepoPaths.YouTubeFixtures, "*.json3");

        Assert.NotEmpty(tracks);
        Assert.All(tracks, track =>
        {
            var id = Path.GetFileName(track).Split('.')[0];
            using var info = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.YouTubeFixtures, id + ".info.json")));
            Assert.StartsWith("Creative Commons Attribution", info.RootElement.GetProperty("license").GetString(), StringComparison.Ordinal);
            Assert.Contains($"`{id}`", credits, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void The_check_itself_recognises_real_looking_addresses_and_hosts()
    {
        var privateHost = string.Join('.', 10, 1, 2, 3); // built at run time so this file does not itself contain one
        Assert.Matches(Ipv4(), $"server at {privateHost} is");
        Assert.False(IsNetworkRange(IPAddress.Parse(privateHost), 8));
        Assert.True(IsNetworkRange(IPAddress.Parse(string.Join('.', 10, 0, 0, 0)), 8));
        var privateName = "nas." + "home.lan";
        Assert.Equal(privateName, UrlHost().Match($"see https://{privateName}/path").Groups[1].Value);
        Assert.DoesNotContain(AllowedHostSuffixes, s => privateName.EndsWith(s, StringComparison.Ordinal));
    }
}
