using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Gists;

/// <param name="MaxParallelSections">How many section summaries may be in flight at once.</param>
public sealed record GistPipelineSettings(string GistLanguage, int TimestampToleranceSeconds, double CharsPerToken, int MaxParallelSections = 3);

/// <summary>Everything the pipeline sends to the model: the captions and the video's public details (FR-020).</summary>
public sealed record GistInput(
    string ItemId,
    VideoDetails Details,
    string CaptionLanguage,
    TranscriptKind CaptionKind,
    IReadOnlyList<TranscriptSegment> Segments);

public sealed record GistPipelineResult
{
    public Gist? Gist { get; private init; }

    public FailureCode? FailureCode { get; private init; }

    public string? FailureMessage { get; private init; }

    public bool IsSuccess => Gist is not null;

    public static GistPipelineResult Success(Gist gist) => new() { Gist = gist };

    public static GistPipelineResult Failed(FailureCode code, string message) => new() { FailureCode = code, FailureMessage = message };
}

/// <summary>
/// Turns captions into a <see cref="Gist"/> (FR-012 – FR-015). A transcript that fits one call is summarised
/// directly; a longer one is split into sections, summarised separately and combined. Sections that fail are
/// reported as uncovered ranges, not hidden. Every model answer is checked by <see cref="FaithfulnessChecker"/>.
/// </summary>
public sealed class GistPipeline(
    ILlmClient llm,
    ILlmTaskCatalog tasks,
    GistPipelineSettings settings,
    TimeProvider time,
    ILogger<GistPipeline> logger)
{
    private const int MaxResectionDepth = 3;

    public async Task<GistPipelineResult> RunAsync(GistInput input, CancellationToken cancellationToken)
    {
        try
        {
            return await RunCoreAsync(input, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            // Misconfiguration (e.g. a context window too small for the prompt), not a provider problem.
            return GistPipelineResult.Failed(FailureCode.InternalError, ex.Message);
        }
    }

    private async Task<GistPipelineResult> RunCoreAsync(GistInput input, CancellationToken ct)
    {
        var gistTask = tasks.Get("gist");
        var maxCharacters = TranscriptSectioner.MaxSectionCharacters(gistTask.InputTokenLimit, gistTask.MaxOutputTokens, settings.CharsPerToken);
        var divisor = 1;

        if (TranscriptSectioner.EstimateCharacters(input.Segments) <= maxCharacters)
        {
            var direct = await CompleteGistAsync(input, TranscriptBody(input.Segments), isNotes: false, nudge: null, ct);
            if (direct.Error is not { Kind: LlmErrorKind.ContextTooLong })
            {
                return await FinishAsync(input, direct, TranscriptBody(input.Segments), isNotes: false, [], ct);
            }

            // The estimate was too optimistic for this model: go through sections, smaller than first guessed.
            logger.LogInformation("Gist for {ItemId} did not fit in one call; summarising in sections", input.ItemId);
            divisor = 2;
        }

        return await MapReduceAsync(input, divisor, ct);
    }

    private async Task<GistPipelineResult> MapReduceAsync(GistInput input, int divisor, CancellationToken ct)
    {
        var sectionTask = tasks.Get("section-summary");
        var sectionMax = Math.Max(
            1,
            TranscriptSectioner.MaxSectionCharacters(sectionTask.InputTokenLimit, sectionTask.MaxOutputTokens, settings.CharsPerToken) / divisor);
        var sections = TranscriptSectioner.Split(input.Segments, sectionMax);

        var perSection = new List<Unit>[sections.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, sections.Count),
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, settings.MaxParallelSections), CancellationToken = ct },
            async (index, token) => perSection[index] = await SummariseAsync(input, sections[index].Segments, depth: 0, token));
        var units = perSection.SelectMany(u => u).ToList();

        var succeeded = units.Where(u => u.Summary is not null).ToList();
        if (succeeded.Count == 0)
        {
            return FromError(units.First().Error!);
        }

        var uncovered = UncoveredRanges(units, input.Details.DurationSeconds);
        var notes = NotesBody(succeeded);
        var result = await CompleteGistAsync(input, notes, isNotes: true, nudge: null, ct);
        return await FinishAsync(input, result, notes, isNotes: true, uncovered, ct);
    }

    /// <summary>Summarises one run of segments, splitting it in two if the model says it is too long.</summary>
    private async Task<List<Unit>> SummariseAsync(GistInput input, IReadOnlyList<TranscriptSegment> segments, int depth, CancellationToken ct)
    {
        var task = tasks.Get("section-summary");
        var request = new LlmRequest(
            "section-summary",
            Fill(PromptTemplates.SectionSystem, input),
            UserContent(input, "Captions:", TranscriptBody(segments)),
            PromptTemplates.Load(PromptTemplates.SectionSchema),
            input.ItemId,
            task.MaxOutputTokens);
        var result = await llm.CompleteStructuredAsync<SectionSummaryOutput>(request, ct);
        ThrowIfCancelled(result.Error, ct);

        if (result.Error is { Kind: LlmErrorKind.ContextTooLong } && depth < MaxResectionDepth && segments.Count > 1)
        {
            var half = Math.Max(1, TranscriptSectioner.EstimateCharacters(segments) / 2);
            var pieces = TranscriptSectioner.Split(segments, half);
            var units = new List<Unit>();
            foreach (var piece in pieces)
            {
                units.AddRange(await SummariseAsync(input, piece.Segments, depth + 1, ct));
            }

            return units;
        }

        return [new Unit(segments, result.IsSuccess ? result.Value : null, result.Error)];
    }

    private async Task<GistPipelineResult> FinishAsync(
        GistInput input,
        LlmResult<GistOutput> first,
        string body,
        bool isNotes,
        IReadOnlyList<TimeRange> uncovered,
        CancellationToken ct)
    {
        var current = first;
        const string KeyPointNudge = "Your previous answer had key points that could not be matched to the captions, or too few of them. "
            + "Give the required number of key points; copy every startSeconds exactly from a [seconds] marker, and copy quotes exactly or use null.";
        const string JumpNudge = "Your previous answer had the verdict \"skim\" but marked no usable key point with worthJumpingTo. "
            + "If you choose \"skim\", set worthJumpingTo to true on the key points that mark the useful parts, with startSeconds copied exactly from a "
            + "[seconds] marker. If you cannot name such parts, choose \"watch\" or \"skip\" instead.";
        var failure = string.Empty;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            ThrowIfCancelled(current.Error, ct);
            if (!current.IsSuccess)
            {
                return FromError(current.Error ?? new LlmError(LlmErrorKind.InvalidOutput, "The model returned no content."));
            }

            var output = current.Value!;
            if (!TryParseVerdict(output.Verdict, out var verdict))
            {
                return GistPipelineResult.Failed(FailureCode.ProviderInvalidResponse, $"The model returned an unknown verdict '{output.Verdict}'.");
            }

            var check = FaithfulnessChecker.Check(
                [.. output.KeyPoints.Select(k => k.ToDraft())], verdict, input.Segments, input.Details.DurationSeconds, settings.TimestampToleranceSeconds);
            foreach (var note in check.Notes)
            {
                logger.LogInformation("Faithfulness check for {ItemId}: {Note}", input.ItemId, note);
            }

            if (!check.NeedsRetry)
            {
                try
                {
                    return GistPipelineResult.Success(Gist.Create(
                        input.ItemId,
                        settings.GistLanguage,
                        output.Tldr,
                        verdict,
                        output.VerdictReason,
                        output.Audience,
                        check.KeyPoints,
                        uncovered,
                        current.Call.Provider,
                        current.Call.Model,
                        time.GetUtcNow(),
                        input.Details.DurationSeconds));
                }
                catch (ArgumentException ex)
                {
                    return GistPipelineResult.Failed(FailureCode.ProviderInvalidResponse, "The model's answer was not a valid gist: " + ex.Message);
                }
            }

            failure = check.MissingJumpTarget
                ? "The model advised skimming the video but did not say which parts to watch."
                : "The model's key points could not be matched to the captions.";
            if (attempt == 0)
            {
                current = await CompleteGistAsync(input, body, isNotes, check.MissingJumpTarget ? JumpNudge : KeyPointNudge, ct);
            }
        }

        return GistPipelineResult.Failed(FailureCode.ProviderInvalidResponse, failure);
    }

    private async Task<LlmResult<GistOutput>> CompleteGistAsync(GistInput input, string body, bool isNotes, string? nudge, CancellationToken ct)
    {
        var task = tasks.Get("gist");
        var content = UserContent(input, isNotes ? "Notes from each part of the video:" : "Captions:", body);
        var request = new LlmRequest(
            "gist",
            Fill(PromptTemplates.GistSystem, input),
            nudge is null ? content : content + "\n\n" + nudge,
            PromptTemplates.Load(PromptTemplates.GistSchema),
            input.ItemId,
            task.MaxOutputTokens);
        var result = await llm.CompleteStructuredAsync<GistOutput>(request, ct);
        ThrowIfCancelled(result.Error, ct);
        return result;
    }

    private string Fill(string templateName, GistInput input)
    {
        var isShort = input.Details.DurationSeconds is null or < Gist.ShortVideoSeconds;
        return PromptTemplates.Fill(
            PromptTemplates.Load(templateName),
            new Dictionary<string, string>
            {
                ["gist_language"] = LanguageName(settings.GistLanguage),
                ["caption_language"] = LanguageName(input.CaptionLanguage),
                ["caption_note"] = input.CaptionKind == TranscriptKind.AutoGenerated
                    ? " (auto-generated, so it may contain recognition errors and little punctuation)"
                    : string.Empty,
                ["key_point_range"] = isShort ? "1 to 5" : $"{Gist.MinKeyPoints} to {Gist.MaxKeyPoints}",
                ["max_candidates"] = "8",
            });
    }

    private string UserContent(GistInput input, string label, string body) =>
        PromptTemplates.Fill(
            PromptTemplates.Load(PromptTemplates.GistUser),
            new Dictionary<string, string>
            {
                ["title"] = input.Details.Title ?? "(unknown)",
                ["channel"] = input.Details.ChannelName ?? "(unknown)",
                ["duration"] = input.Details.DurationSeconds is { } d ? FormatClock(d) : "unknown",
                ["caption_kind"] = input.CaptionKind == TranscriptKind.Human ? "human-written captions" : "auto-generated captions",
                ["body_label"] = label,
                ["body"] = body,
            });

    private static string TranscriptBody(IEnumerable<TranscriptSegment> segments)
    {
        var builder = new StringBuilder();
        foreach (var segment in segments)
        {
            builder.Append('[').Append((int)Math.Floor(segment.StartSeconds)).Append("] ").Append(segment.Text).Append('\n');
        }

        return builder.ToString().TrimEnd('\n');
    }

    private static string NotesBody(IReadOnlyList<Unit> units)
    {
        var builder = new StringBuilder();
        var part = 1;
        foreach (var unit in units)
        {
            builder.Append("Part ").Append(part++).Append(" (")
                .Append(FormatClock((int)unit.Segments[0].StartSeconds)).Append(" to ").Append(FormatClock((int)Math.Ceiling(unit.Segments[^1].EndSeconds))).Append("):\n");
            builder.Append(unit.Summary!.Notes.Trim()).Append('\n');
            foreach (var point in unit.Summary.KeyPoints)
            {
                builder.Append('[').Append(point.StartSeconds).Append("] ").Append(point.Text);
                if (!string.IsNullOrWhiteSpace(point.Quote))
                {
                    builder.Append(" | quote: \"").Append(point.Quote.Trim()).Append('"');
                }

                builder.Append('\n');
            }

            builder.Append('\n');
        }

        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>The stretches of video whose sections failed, merged where they touch.</summary>
    private static List<TimeRange> UncoveredRanges(IReadOnlyList<Unit> units, int? duration)
    {
        var ranges = new List<TimeRange>();
        for (var i = 0; i < units.Count; i++)
        {
            if (units[i].Summary is not null)
            {
                continue;
            }

            var start = (int)Math.Floor(units[i].Segments[0].StartSeconds);
            var end = i + 1 < units.Count
                ? (int)Math.Floor(units[i + 1].Segments[0].StartSeconds)
                : Math.Max((int)Math.Ceiling(units[i].Segments[^1].EndSeconds), duration ?? 0);
            if (duration is { } d)
            {
                end = Math.Min(end, d);
            }

            end = Math.Max(end, start + 1);
            if (ranges.Count > 0 && ranges[^1].EndSeconds >= start)
            {
                ranges[^1] = new TimeRange(ranges[^1].StartSeconds, Math.Max(ranges[^1].EndSeconds, end));
            }
            else
            {
                ranges.Add(new TimeRange(start, end));
            }
        }

        return ranges;
    }

    private static GistPipelineResult FromError(LlmError error) => error.Kind switch
    {
        LlmErrorKind.Unavailable => GistPipelineResult.Failed(FailureCode.ProviderUnavailable, error.Message),
        LlmErrorKind.InvalidOutput => GistPipelineResult.Failed(FailureCode.ProviderInvalidResponse, error.Message),
        LlmErrorKind.ContextTooLong => GistPipelineResult.Failed(FailureCode.ProviderInvalidResponse, "The captions are too long for the configured model: " + error.Message),
        _ => GistPipelineResult.Failed(FailureCode.InternalError, error.Message),
    };

    private static void ThrowIfCancelled(LlmError? error, CancellationToken ct)
    {
        if (error is { Kind: LlmErrorKind.Cancelled })
        {
            throw new OperationCanceledException(ct);
        }
    }

    private static bool TryParseVerdict(string value, out Verdict verdict) =>
        Enum.TryParse(value, ignoreCase: true, out verdict) && Enum.IsDefined(verdict);

    private static string LanguageName(string code)
    {
        try
        {
            var name = CultureInfo.GetCultureInfo(code).EnglishName;
            return $"{name} ({code})";
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }

    private static string FormatClock(int seconds) =>
        seconds >= 3600 ? $"{seconds / 3600}:{seconds % 3600 / 60:00}:{seconds % 60:00}" : $"{seconds / 60}:{seconds % 60:00}";

    private sealed record Unit(IReadOnlyList<TranscriptSegment> Segments, SectionSummaryOutput? Summary, LlmError? Error);
}
