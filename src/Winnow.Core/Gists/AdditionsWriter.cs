using System.Text;
using Microsoft.Extensions.Logging;
using Winnow.Core.Llm;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Gists;

/// <param name="Additions">Null when they could not be made; then <paramref name="Error"/> says why.</param>
public sealed record AdditionsResult(IReadOnlyList<Addition>? Additions, LlmError? Error);

/// <summary>
/// Lists what watching adds for a gist that was made without it (003 FR-017, research R7): reads the stored gist and captions and
/// returns only the list, so the gist cannot change. Captions too long for one call are read in sections, each with an equal share of
/// the places. New gists get their list from <see cref="GistPipeline"/>.
/// </summary>
public sealed class AdditionsWriter(ILlmClient llm, ILlmTaskCatalog tasks, GistPipelineSettings settings, ILogger<AdditionsWriter> logger)
{
    public const string TaskName = "additions";

    private const int MaxHalvings = 3;

    public async Task<AdditionsResult> WriteAsync(Gist gist, Transcript transcript, int? durationSeconds, CancellationToken cancellationToken, string? checkId = null)
    {
        var gistText = GistText(gist);
        for (var halvings = 0; ; halvings++)
        {
            var sections = Sections(transcript, gistText, 1 << halvings);
            var (found, error) = await ReadAsync(gist, gistText, transcript, sections, checkId, cancellationToken);
            if (error is { Kind: LlmErrorKind.ContextTooLong } && halvings < MaxHalvings)
            {
                // The estimate was too optimistic for this model: try again with smaller sections.
                continue;
            }

            if (error is not null)
            {
                return new AdditionsResult(null, error);
            }

            var check = FaithfulnessChecker.CheckAdditions(
                SpreadOut(found, Addition.MaxCount), transcript.Segments, durationSeconds, settings.TimestampToleranceSeconds, gist.UncoveredRanges);
            foreach (var note in check.Notes)
            {
                logger.LogInformation("Faithfulness check for {ItemId}: {Note}", gist.ItemId, note);
            }

            return new AdditionsResult(check.Additions, null);
        }
    }

    /// <summary>How many model calls the list of this gist takes, as long as none has to be repeated (003 FR-031).</summary>
    public int CountCalls(Gist gist, Transcript transcript) => Sections(transcript, GistText(gist), 1).Count;

    private IReadOnlyList<TranscriptSection> Sections(Transcript transcript, string gistText, int divisor)
    {
        var task = tasks.Get(TaskName);
        var room = TranscriptSectioner.MaxSectionCharacters(task.InputTokenLimit, task.MaxOutputTokens, settings.CharsPerToken) - gistText.Length;
        return TranscriptSectioner.Split(transcript.Segments, Math.Max(1, room / divisor));
    }

    private async Task<(List<AdditionOutput> Found, LlmError? Error)> ReadAsync(
        Gist gist, string gistText, Transcript transcript, IReadOnlyList<TranscriptSection> sections, string? checkId, CancellationToken ct)
    {
        var system = PromptTemplates.Fill(
            PromptTemplates.Load(PromptTemplates.AdditionsSystem),
            new Dictionary<string, string>
            {
                ["gist_language"] = LanguageNames.For(gist.Language),
                ["caption_language"] = LanguageNames.For(transcript.Language),
                ["caption_note"] = GistPipeline.CaptionNote(transcript.Kind),
                ["max_additions"] = Math.Max(1, Addition.MaxCount / sections.Count).ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
        var found = new List<AdditionOutput>();
        foreach (var section in sections)
        {
            var request = new LlmRequest(
                TaskName,
                system,
                $"The gist:\n{gistText}\n\nCaptions:\n{GistPipeline.TranscriptBody(section.Segments)}",
                PromptTemplates.Load(PromptTemplates.AdditionsSchema),
                gist.ItemId,
                tasks.Get(TaskName).MaxOutputTokens,
                checkId);
            var result = await llm.CompleteStructuredAsync<AdditionsOutput>(request, ct);
            if (result.Error is { Kind: LlmErrorKind.Cancelled })
            {
                throw new OperationCanceledException(ct);
            }

            if (!result.IsSuccess)
            {
                return ([], result.Error ?? new LlmError(LlmErrorKind.InvalidOutput, "The model returned no content."));
            }

            found.AddRange(result.Value!.Additions);
        }

        return (found, null);
    }

    private static string GistText(Gist gist)
    {
        var builder = new StringBuilder("TL;DR: ").Append(gist.Tldr).Append("\nKey points:");
        foreach (var point in gist.KeyPoints)
        {
            builder.Append("\n[").Append(point.StartSeconds).Append("] ").Append(point.Text);
        }

        return builder.ToString();
    }

    /// <summary>Very long captions can have more sections than there are places: then keep places from all over the source.</summary>
    private static IReadOnlyList<AdditionOutput> SpreadOut(List<AdditionOutput> found, int max) =>
        found.Count <= max ? found : [.. Enumerable.Range(0, max).Select(i => found[i * found.Count / max])];
}
