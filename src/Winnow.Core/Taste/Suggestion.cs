using System.Text.Json.Serialization;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

[JsonConverter(typeof(JsonStringEnumConverter<JumpTarget>))]
public enum JumpTarget
{
    KeyPoint,
    Addition,
}

/// <summary>A place that a Skim marks as worth jumping to: a key point, or an addition that is substance, by its number in the gist.</summary>
public sealed record JumpMark(JumpTarget Target, int Ordinal);

/// <summary>What the verdict step answered, after its checks and before it is stored.</summary>
public sealed record VerdictDraft(Verdict Verdict, string Reason, bool CloseCall, IReadOnlyList<JumpMark> JumpTo, string Provider, string Model);

/// <summary>
/// A verdict that Winnow made for a gist (spec 003, "Making the verdict"). What it says is never changed after it was stored: suggesting
/// again adds another one. So a rating can always point at the suggestion it answered (003 research R8).
/// </summary>
public sealed class Suggestion
{
    private Suggestion()
    {
    }

    public string Id { get; private set; } = string.Empty;

    public string ItemId { get; private set; } = string.Empty;

    /// <summary>It came with a kept rating from a gist that was deleted. Such a suggestion is never shown as the current one.</summary>
    public bool OfEarlierGist { get; private set; }

    public Verdict Verdict { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    /// <summary>A Skip for which Skim or Watch was nearly as good an answer (003 FR-015a).</summary>
    public bool CloseCall { get; private set; }

    public IReadOnlyList<JumpMark> JumpTo { get; private set; } = [];

    /// <summary>False only for suggestions from before spec 003, which were made together with the gist.</summary>
    public bool WithAdditions { get; private set; }

    /// <summary>The description it was made with (<see cref="TasteText.Hash"/>); null for suggestions from before spec 003.</summary>
    public string? TasteHash { get; private set; }

    /// <summary>The ratings that were given to the model.</summary>
    public IReadOnlyList<string> RatingIds { get; private set; } = [];

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Suggestion Create(string id, string itemId, VerdictDraft draft, string tasteHash, IReadOnlyList<string> ratingIds, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(draft.Reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(tasteHash);
        if (draft.CloseCall && draft.Verdict != Verdict.Skip)
        {
            throw new ArgumentException("Only a Skip can be a close call.", nameof(draft));
        }

        if (draft.Verdict == Verdict.Skim != draft.JumpTo.Count > 0)
        {
            throw new ArgumentException("A Skim marks at least one place worth jumping to, and no other verdict marks any.", nameof(draft));
        }

        return new Suggestion
        {
            Id = id,
            ItemId = itemId,
            Verdict = draft.Verdict,
            Reason = draft.Reason.Trim(),
            CloseCall = draft.CloseCall,
            JumpTo = [.. draft.JumpTo],
            WithAdditions = true,
            TasteHash = tasteHash,
            RatingIds = [.. ratingIds],
            Provider = draft.Provider,
            Model = draft.Model,
            CreatedAt = now,
        };
    }

    public bool MarksKeyPoint(int ordinal) => JumpTo.Contains(new JumpMark(JumpTarget.KeyPoint, ordinal));

    public bool MarksAddition(int ordinal) => JumpTo.Contains(new JumpMark(JumpTarget.Addition, ordinal));

    /// <summary>The one to show: the newest that belongs to the gist the item has now.</summary>
    public static Suggestion? Current(IEnumerable<Suggestion> ofItem) =>
        ofItem.Where(s => !s.OfEarlierGist).OrderByDescending(s => s.Id, StringComparer.Ordinal).FirstOrDefault();
}
