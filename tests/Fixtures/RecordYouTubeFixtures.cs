// Re-records the YouTube fixtures under tests/Fixtures/youtube from live videos.
//
//   dotnet run tests/Fixtures/RecordYouTubeFixtures.cs -- --yt-dlp /path/to/yt-dlp --out tests/Fixtures/youtube
//
// The network is used ONLY by this script, never by the test suite. Output is trimmed to
// the fields Winnow reads (video details and the caption-track listing) and the json3
// caption files are cut to the first N events, so fixtures stay small. See ../README.md.
#:property PublishAot=false
#:property ManagePackageVersionsCentrally=false
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

string Arg(string name, string fallback)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
}

var ytDlp = Arg("--yt-dlp", "yt-dlp");
var outDir = Arg("--out", "tests/Fixtures/youtube");
Directory.CreateDirectory(outDir);

// (video id, caption track key to download or null, track is auto-generated, max json3 events kept)
// Only videos their publisher released under Creative Commons Attribution: these files are committed. See ATTRIBUTION.md.
var videos = new (string Id, string? Track, bool Auto, int MaxEvents)[]
{
    ("Jcl3--cbULk", "en", false, 100),                 // human English captions, 26 min talk
    ("aqz-KE-bpKQ", "en-orig", true, 60),              // auto-generated captions only, a film without dialogue
    ("z04waXBXrAM", "de", false, 80),                  // non-English (German) human captions
    ("iufG3-wrFHA", "en", false, 40),                  // language not reported, 92 s, several speakers
    ("XUY01kW8p2o", "en-ehkg1hFWq8A", false, 60),      // regional language (en-US), human track key with an id suffix
    ("1Q8s16b39q8", "en-orig", true, 40),              // every human track is a translation, so the auto original is right
};

// With --samples, records the eval videos in full instead, for a git-ignored folder: whole transcripts belong to the
// people who made the videos and must not be committed.
//   ... -- --yt-dlp /path/to/yt-dlp --samples evals/Winnow.Evals/samples.json --out evals/recordings
var samplesFile = Arg("--samples", "");
if (samplesFile.Length > 0)
{
    videos = [.. JsonNode.Parse(File.ReadAllText(samplesFile))!["samples"]!.AsArray().Select(s =>
        (s!["video"]!.GetValue<string>(), (string?)s["track"]!.GetValue<string>(), s["kind"]!.GetValue<string>() != "human", int.MaxValue))];
}

const string MissingVideoId = "aaaaaaaaaaa";

(int Exit, string Out, string Err) Run(params string[] a)
{
    var psi = new ProcessStartInfo(ytDlp) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var x in a)
    {
        psi.ArgumentList.Add(x);
    }

    using var p = Process.Start(psi)!;
    var o = p.StandardOutput.ReadToEndAsync();
    var e = p.StandardError.ReadToEndAsync();
    p.WaitForExit();
    return (p.ExitCode, o.Result, e.Result);
}

JsonObject TrackListing(JsonNode? node, bool limitTranslations)
{
    var result = new JsonObject();
    var extra = 0;
    foreach (var (key, value) in node?.AsObject() ?? [])
    {
        var isOriginal = key.EndsWith("-orig", StringComparison.Ordinal);
        if (limitTranslations && !isOriginal && extra++ >= 5)
        {
            continue;
        }

        var entries = new JsonArray();
        foreach (var entry in value!.AsArray())
        {
            var ext = entry!["ext"]?.GetValue<string>();
            if (ext == "json3" || key == "live_chat")
            {
                entries.Add(new JsonObject { ["ext"] = ext, ["name"] = entry["name"]?.GetValue<string>() });
            }
        }

        result[key] = entries;
    }

    return result;
}

JsonObject Trim(JsonObject info)
{
    var trimmed = new JsonObject();
    foreach (var key in new[] { "id", "title", "channel", "channel_url", "uploader_url", "duration", "thumbnail", "upload_date", "language", "live_status", "availability", "license" })
    {
        trimmed[key] = info[key]?.DeepClone();
    }

    trimmed["subtitles"] = TrackListing(info["subtitles"], limitTranslations: false);
    trimmed["automatic_captions"] = TrackListing(info["automatic_captions"], limitTranslations: true);
    return trimmed;
}

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

foreach (var (id, track, auto, maxEvents) in videos)
{
    Console.WriteLine($"Recording {id} ...");
    var (code, stdout, stderr) = Run("--dump-single-json", "--skip-download", "--no-playlist", "--no-warnings", $"https://www.youtube.com/watch?v={id}");
    if (code != 0)
    {
        Console.Error.WriteLine($"  yt-dlp failed ({code}): {stderr}");
        continue;
    }

    var info = JsonNode.Parse(stdout)!.AsObject();
    if (samplesFile.Length == 0 && info["license"]?.GetValue<string>()?.StartsWith("Creative Commons Attribution", StringComparison.Ordinal) != true)
    {
        Console.Error.WriteLine($"  skipped: {id} is not marked Creative Commons Attribution, so its captions must not be committed");
        continue;
    }

    File.WriteAllText(Path.Combine(outDir, $"{id}.info.json"), Trim(info).ToJsonString(jsonOptions) + "\n");

    if (track is null)
    {
        continue;
    }

    var tmp = Path.Combine(Path.GetTempPath(), "winnow-fixture-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tmp);
    try
    {
        Run(auto ? "--write-auto-subs" : "--write-subs", "--skip-download", "--sub-langs", track, "--sub-format", "json3",
            "--no-playlist", "--no-warnings", "-o", Path.Combine(tmp, "%(id)s"), $"https://www.youtube.com/watch?v={id}");
        var file = Directory.GetFiles(tmp, "*.json3").FirstOrDefault();
        if (file is null)
        {
            Console.Error.WriteLine($"  no json3 downloaded for {id}/{track}");
            continue;
        }

        var caption = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        var events = caption["events"]!.AsArray();
        var kept = new JsonArray();
        foreach (var e in events.Take(maxEvents))
        {
            kept.Add(e!.DeepClone());
        }

        caption["events"] = kept;
        File.WriteAllText(Path.Combine(outDir, $"{id}.{track}.json3"), caption.ToJsonString(new JsonSerializerOptions { WriteIndented = false }) + "\n");
    }
    finally
    {
        Directory.Delete(tmp, recursive: true);
    }
}

if (samplesFile.Length > 0)
{
    return;
}

Console.WriteLine($"Recording error for missing video {MissingVideoId} ...");
var missing = Run("--dump-single-json", "--skip-download", "--no-playlist", "--no-warnings", $"https://www.youtube.com/watch?v={MissingVideoId}");
File.WriteAllText(Path.Combine(outDir, $"{MissingVideoId}.error.txt"), missing.Err);
Console.WriteLine("Done. Synthetic error fixtures (private, premiere, age, region, bot check, rate limit) are hand-written; see README.md.");
