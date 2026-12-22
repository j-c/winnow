using System.Globalization;
using System.Text.Json.Serialization;
using Winnow.Core.Gists;
using Winnow.Core.Llm;

namespace Winnow.Core.Taste;

/// <summary>Model output of the verdict step (specs/003-owner-taste/contracts/verdict-output.schema.json).</summary>
public sealed record VerdictOutput(
    [property: JsonPropertyName("verdictReason")] string VerdictReason,
    [property: JsonPropertyName("verdict")] string Verdict,
    [property: JsonPropertyName("jumpTo")] IReadOnlyList<string> JumpTo,
    [property: JsonPropertyName("closeCall")] bool CloseCall);

/// <param name="Verdict">Null when there is none; then <paramref name="Error"/> says why.</param>
public sealed record VerdictResult(VerdictDraft? Verdict, LlmError? Error);

/// <summary>
/// Asks the model for a verdict on a finished gist and checks the answer (003 FR-015): whatever the taste description says, the answer
/// keeps its form, marks only places that exist and are worth it, and is a close call only when it is a Skip.
/// </summary>
public sealed class VerdictMaker(ILlmClient llm, ILlmTaskCatalog tasks)
{
    public const string TaskName = "verdict";

    private const string JumpNudge = "Your previous answer had the verdict \"skim\" but no usable label in jumpTo. If you choose \"skim\", name the key points or "
        + "the substance parts worth jumping to by their labels. If you cannot name any, choose \"watch\" or \"skip\" instead.";

    public async Task<VerdictResult> MakeAsync(
        Gist gist, int? durationSeconds, string taste, IReadOnlyList<RatedItem> ratings, CancellationToken cancellationToken, string? checkId = null)
    {
        var system = VerdictPrompt.System(taste, gist.Language, ratings.Count > 0);
        var user = VerdictPrompt.User(gist, durationSeconds, ratings);
        var task = tasks.Get(TaskName);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var request = new LlmRequest(
                TaskName,
                system,
                attempt == 0 ? user : user + "\n\n" + JumpNudge,
                PromptTemplates.Load(PromptTemplates.VerdictSchema),
                gist.ItemId,
                task.MaxOutputTokens,
                checkId);
            var result = await llm.CompleteStructuredAsync<VerdictOutput>(request, cancellationToken);
            if (result.Error is { Kind: LlmErrorKind.Cancelled })
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (!result.IsSuccess)
            {
                return new VerdictResult(null, result.Error ?? new LlmError(LlmErrorKind.InvalidOutput, "The model returned no content."));
            }

            var output = result.Value!;
            if (!Enum.TryParse<Verdict>(output.Verdict, ignoreCase: true, out var verdict) || !Enum.IsDefined(verdict) || string.IsNullOrWhiteSpace(output.VerdictReason))
            {
                return new VerdictResult(null, new LlmError(LlmErrorKind.InvalidOutput, "The model returned no usable verdict."));
            }

            var marks = verdict == Verdict.Skim ? UsableMarks(output.JumpTo, gist) : [];
            if (verdict != Verdict.Skim || marks.Count > 0)
            {
                return new VerdictResult(
                    new VerdictDraft(verdict, output.VerdictReason.Trim(), output.CloseCall && verdict == Verdict.Skip, marks, result.Call.Provider, result.Call.Model),
                    null);
            }
        }

        return new VerdictResult(null, new LlmError(LlmErrorKind.InvalidOutput, "The model advised skimming but did not say which parts to watch."));
    }

    /// <summary>The marks that name a key point (K1) or a substance part of what watching adds (A1). Filler is never worth jumping to.</summary>
    private static List<JumpMark> UsableMarks(IReadOnlyList<string> labels, Gist gist)
    {
        var marks = new List<JumpMark>();
        foreach (var label in labels.Distinct(StringComparer.Ordinal))
        {
            if (label.Length < 2 || !int.TryParse(label.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
            {
                continue;
            }

            if (label[0] == 'K' && number <= gist.KeyPoints.Count)
            {
                marks.Add(new JumpMark(JumpTarget.KeyPoint, number));
            }
            else if (label[0] == 'A' && number <= gist.Additions!.Count && gist.Additions[number - 1].Kind == AdditionKind.Substance)
            {
                marks.Add(new JumpMark(JumpTarget.Addition, number));
            }
        }

        return marks;
    }
}
