using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Ids;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;
using Winnow.Evals;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Llm;
using Winnow.TestSupport;

// Runs the real gist pipeline and verdict step against recorded captions with the configured models, then checks the results.
// Configure it like the app: Llm__Providers__main__ApiKey etc. as environment variables, or files in --secrets.
//   dotnet run --project evals/Winnow.Evals -- [--secrets /path/to/secret/files] [--only <videoId>[,<videoId>…]]
//     [--captions evals/recordings]   full recordings (see tests/Fixtures/README.md) instead of the shortened fixtures
//     [--repeat 5]                    runs of each sample: verdicts vary, so one run says little
//     [--parallel 4]                  runs at the same time; providers refuse too many
//     [--taste yes]                   instead of the samples: do ratings teach it the taste of three invented owners? (taste-samples.json)
//     [--tags yes]                    instead of the samples: do gists on one subject share a tag, and others none? (tag-samples.json)
//     [--tags makers]                 only the last part of it: is the maker's name a tag when, and only when, the gist is about it?
//     [--units yes]                   instead of the samples: do measurements have their unit, also when nobody says it? (unit-samples.json)
var options = ParseArguments(args);
var configuration = new ConfigurationBuilder()
    .AddEnvironmentVariables()
    .AddKeyPerFile(options.SecretsDirectory, optional: true)
    .Build();

var services = new ServiceCollection();
services.AddLogging(b => b.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<IIdGenerator, UlidGenerator>();
services.AddSingleton<ILlmCallRecorder, ConsoleRecorder>();
services.AddWinnowIntegrationOptions(configuration);
services.AddWinnowLlm();
using var provider = services.BuildServiceProvider();

var llm = provider.GetRequiredService<IOptions<LlmOptions>>().Value;
var settings = new GistPipelineSettings(configuration["Winnow:GistLanguage"] ?? "en", 15, llm.CharsPerToken);
var pipeline = new GistPipeline(
    provider.GetRequiredService<ILlmClient>(),
    provider.GetRequiredService<ILlmTaskCatalog>(),
    settings,
    TimeProvider.System,
    provider.GetRequiredService<ILoggerFactory>().CreateLogger<GistPipeline>());

var maker = new VerdictMaker(provider.GetRequiredService<ILlmClient>(), provider.GetRequiredService<ILlmTaskCatalog>());

var tagger = new TagMaker(provider.GetRequiredService<ILlmClient>(), provider.GetRequiredService<ILlmTaskCatalog>());

if (options.Tags)
{
    return await TagEval.RunAsync(tagger, options.Repeat, options.Parallel, options.OnlyMakers);
}

if (options.Units)
{
    return await UnitEval.RunAsync(pipeline, options.Repeat, options.Parallel);
}

if (options.Taste)
{
    return await TasteEval.RunAsync(maker, options.Repeat, options.Parallel);
}

var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples.json"))).RootElement;
var samples = manifest.GetProperty("samples").EnumerateArray().Where(s => options.Only is null || options.Only.Contains(s.GetProperty("video").GetString())).ToList();
var work = from sample in samples from run in Enumerable.Range(1, options.Repeat) select (sample, run);
var outcomes = new ConcurrentBag<Outcome>();
var tagged = new ConcurrentBag<bool>();

// A provider answers too many calls at once with HTTP 429, and then the run says nothing about the prompts.
await Parallel.ForEachAsync(work, new ParallelOptions { MaxDegreeOfParallelism = options.Parallel }, async (w, _) => outcomes.Add(await RunAsync(w.sample, w.run)));

Console.WriteLine();
if (outcomes.IsEmpty)
{
    Console.WriteLine("No sample matched.");
    return 1;
}

Report(outcomes, manifest.GetProperty("baseline"));
Console.WriteLine($"== Tags: {tagged.Count(t => t)} of {tagged.Count} gists have 3 to 5 that follow the rules (005 SC-003: at least 95%). A person reads them for SC-005.");
var failures = outcomes.Sum(o => o.Failures);
Console.WriteLine(failures == 0 ? $"All checks passed on {outcomes.Count} run(s). A person should still read the gists above (SC-004)." : $"{failures} check(s) failed.");
return failures > 0 ? 1 : 0;

async Task<Outcome> RunAsync(JsonElement sample, int run)
{
    var video = sample.GetProperty("video").GetString()!;
    var log = new StringBuilder();
    var usage = ConsoleRecorder.Begin(log);
    var failed = 0;
    void Check(bool passed, string text)
    {
        log.AppendLine($"   {(passed ? "PASS" : "FAIL")}  {text}");
        failed += passed ? 0 : 1;
    }

    Outcome Finish(bool? asExpected = null, bool closeCall = false, bool entertainment = false)
    {
        lock (outcomes)
        {
            Console.Write(log);
        }

        return new Outcome(video, sample.GetProperty("note").GetString()!, failed, asExpected, closeCall, entertainment, usage.Weighted, usage.Model);
    }

    var kind = sample.GetProperty("kind").GetString() == "human" ? TranscriptKind.Human : TranscriptKind.AutoGenerated;
    var content = FixtureCaptions.Load(video, sample.GetProperty("track").GetString()!, kind, sample.GetProperty("language").GetString()!, options.Captions);
    log.AppendLine().AppendLine($"== {video} run {run}: {content.Details.Title} ({sample.GetProperty("note").GetString()})");

    if (sample.GetProperty("expect").GetString() == "insufficient_speech")
    {
        var transcript = Transcript.Create("eval", content.Language, content.Kind, content.Segments);
        Check(transcript.SpokenWordCount < 20, $"refused as too little speech ({transcript.SpokenWordCount} spoken words)");
        return Finish();
    }

    var result = await pipeline.RunAsync(new GistInput("eval-" + video, content.Details, content.Language, content.Kind, content.Segments), CancellationToken.None);
    if (result.Gist is not { } gist)
    {
        Check(false, $"no gist: {result.FailureCode} {result.FailureMessage}");
        return Finish();
    }

    log.AppendLine($"   TL;DR: {gist.Tldr}");
    foreach (var point in gist.KeyPoints)
    {
        log.AppendLine($"   K{point.Ordinal,-3}{point.StartSeconds,6}s  {point.Text}{(point.Quote is null ? string.Empty : $"  [\"{point.Quote}\"]")}");
    }

    log.AppendLine($"   Best for: {gist.Audience}");
    for (var i = 0; i < gist.Additions!.Count; i++)
    {
        log.AppendLine($"   A{i + 1,-3}{gist.Additions[i].StartSeconds,6}s  {gist.Additions[i].Kind,-9}  {gist.Additions[i].What}");
    }

    log.AppendLine($"   By time: {TimeShares.Of(gist, content.Details.DurationSeconds)}");
    foreach (var finding in EvalChecks.Run(gist, content.Segments, content.Details.DurationSeconds, settings.GistLanguage, settings.TimestampToleranceSeconds))
    {
        Check(finding.Passed, $"{finding.Check}: {finding.Detail}");
    }

    // Each sample alone: whether tags are used again is what --tags yes looks at.
    var tags = await TagEval.TagsAsync(tagger, gist, content.Details.Title, new LibraryTags([]), CancellationToken.None);
    log.AppendLine($"   Tags: {string.Join(", ", tags.Tags)}{tags.Error}");
    var tagFindings = EvalChecks.RunTags(tags.Tags, tags.Dropped);
    foreach (var finding in tagFindings)
    {
        Check(finding.Passed, $"{finding.Check}: {finding.Detail}");
    }

    tagged.Add(tagFindings.All(f => f.Passed));

    var judged = await maker.MakeAsync(gist, content.Details.DurationSeconds, TasteText.Default, [], CancellationToken.None);
    if (judged.Verdict is not { } verdict)
    {
        Check(false, $"no verdict: {judged.Error}");
        return Finish(asExpected: sample.TryGetProperty("verdicts", out _) ? false : null);
    }

    log.AppendLine($"   Verdict: {verdict.Verdict}{(verdict.CloseCall ? " (close call)" : string.Empty)}: {verdict.Reason}{(verdict.JumpTo.Count == 0 ? string.Empty : $" Jump to {string.Join(", ", verdict.JumpTo.Select(m => $"{(m.Target == JumpTarget.KeyPoint ? 'K' : 'A')}{m.Ordinal}"))}.")}");
    if (!sample.TryGetProperty("verdicts", out var accepted))
    {
        return Finish();
    }

    var wanted = accepted.EnumerateArray().Select(v => v.GetString()!).ToList();
    var agrees = wanted.Contains(verdict.Verdict.ToString(), StringComparer.OrdinalIgnoreCase);

    // Not a failed check: verdicts vary from run to run, so what counts is how often they agree (003 SC-003).
    log.AppendLine($"   {(agrees ? "as expected" : "NOT as expected")}: {verdict.Verdict}, wanted {string.Join(" or ", wanted)}");
    return Finish(agrees, verdict.CloseCall, sample.TryGetProperty("entertainment", out var e) && e.GetBoolean());
}

static void Report(IReadOnlyCollection<Outcome> outcomes, JsonElement baseline)
{
    var judged = outcomes.Where(o => o.AsExpected is not null).ToList();
    if (judged.Count == 0)
    {
        return;
    }

    Console.WriteLine("== Verdicts with the default description (003 SC-003)");
    foreach (var sample in judged.GroupBy(o => (o.Video, o.Note)))
    {
        Console.WriteLine($"   {sample.Count(o => o.AsExpected == true)} of {sample.Count()} as expected, {sample.Count(o => o.CloseCall)} close call(s): {sample.Key.Video} ({sample.Key.Note})");
    }

    Console.WriteLine($"   {judged.Count(o => o.AsExpected == true)} of {judged.Count} as expected");
    var fun = judged.Where(o => o.Entertainment).ToList();
    Console.WriteLine($"   {fun.Count(o => o.CloseCall)} of {fun.Count} entertainment runs marked as a close call (SC-008: at most 1 of 5)");

    // An output token counts as five input tokens (SC-011). The baseline is one gist with its verdict in v0.1.0, on one model only.
    var before = baseline.GetProperty("weightedTokens");
    var comparable = judged.Where(o => o.Model == baseline.GetProperty("model").GetString() && before.TryGetProperty(o.Video, out _)).ToList();
    if (comparable.Count > 0)
    {
        double now = comparable.Sum(o => o.WeightedTokens);
        double then = comparable.Sum(o => before.GetProperty(o.Video).GetInt32());
        Console.WriteLine($"   {now / then:0.00} times the tokens of v0.1.0, without ratings (SC-011: at most 1.5 with 30 ratings)");
    }
}

static EvalOptions ParseArguments(string[] args)
{
    var options = new EvalOptions();
    for (var i = 0; i + 1 < args.Length; i += 2)
    {
        options = args[i] switch
        {
            "--secrets" => options with { SecretsDirectory = args[i + 1] },
            "--only" => options with { Only = args[i + 1].Split(',') },
            "--captions" => options with { Captions = Path.GetFullPath(args[i + 1]) },
            "--repeat" => options with { Repeat = int.Parse(args[i + 1], CultureInfo.InvariantCulture) },
            "--taste" => options with { Taste = args[i + 1] == "yes" },
            "--tags" => options with { Tags = args[i + 1] is "yes" or "makers", OnlyMakers = args[i + 1] == "makers" },
            "--units" => options with { Units = args[i + 1] == "yes" },
            "--parallel" => options with { Parallel = int.Parse(args[i + 1], CultureInfo.InvariantCulture) },
            _ => throw new ArgumentException($"Unknown argument {args[i]}."),
        };
    }

    return options;
}

internal sealed record EvalOptions(string SecretsDirectory = "/run/secrets", IReadOnlyList<string>? Only = null, string? Captions = null, int Repeat = 1, int Parallel = 4, bool Taste = false, bool Tags = false, bool OnlyMakers = false, bool Units = false);

/// <param name="AsExpected">Null for a sample without an expected verdict.</param>
internal sealed record Outcome(string Video, string Note, int Failures, bool? AsExpected, bool CloseCall, bool Entertainment, long WeightedTokens, string? Model);

/// <summary>Writes each model call's usage into the log of its run instead of storing it, and adds up its tokens.</summary>
internal sealed class ConsoleRecorder : ILlmCallRecorder
{
    private static readonly AsyncLocal<Usage?> Current = new();

    public static Usage Begin() => Begin(new StringBuilder());

    public static Usage Begin(StringBuilder log) => Current.Value = new Usage(log);

    public Task RecordAsync(LlmCallRecord record, CancellationToken cancellationToken)
    {
        if (Current.Value is { } usage)
        {
            lock (usage)
            {
                usage.Log.AppendLine($"   [{record.Task}] {record.Provider}/{record.Model} {record.Outcome} in {record.LatencyMs} ms, tokens {record.InputTokens}+{record.OutputTokens}{(record.ReportedCost is { } cost ? $", reported cost {cost} {record.ReportedCostCurrency}" : string.Empty)}");
                usage.Weighted += (record.InputTokens ?? 0) + (5 * (record.OutputTokens ?? 0));
                usage.Model ??= record.Model;
            }
        }

        return Task.CompletedTask;
    }

    internal sealed class Usage(StringBuilder log)
    {
        public StringBuilder Log { get; } = log;

        public long Weighted { get; set; }

        public string? Model { get; set; }
    }
}
