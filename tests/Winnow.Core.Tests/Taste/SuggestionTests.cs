using System.Reflection;
using Winnow.Core.Gists;
using Winnow.Core.Taste;

namespace Winnow.Core.Tests.Taste;

/// <summary>data-model.md Suggestion and TasteText.</summary>
public class SuggestionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private static Suggestion Make(string id = "01A", Verdict verdict = Verdict.Watch, bool closeCall = false, string reason = " Because. ", params JumpMark[] marks) =>
        Suggestion.Create(id, "item", new VerdictDraft(verdict, reason, closeCall, marks, "main", "model"), "hash", ["r1"], Now);

    private static Suggestion Earlier(string id)
    {
        var suggestion = Make(id);
        typeof(Suggestion).GetProperty(nameof(Suggestion.OfEarlierGist), BindingFlags.Public | BindingFlags.Instance)!.SetValue(suggestion, true);
        return suggestion;
    }

    [Fact]
    public void Keeps_what_it_was_made_with()
    {
        var s = Make(verdict: Verdict.Skim, marks: [new(JumpTarget.KeyPoint, 2), new(JumpTarget.Addition, 3)]);

        Assert.Equal(("01A", "item", "Because.", "hash", "main", "model"), (s.Id, s.ItemId, s.Reason, s.TasteHash, s.Provider, s.Model));
        Assert.Equal(["r1"], s.RatingIds);
        Assert.Equal(Now, s.CreatedAt);
        Assert.True(s.WithAdditions);
        Assert.False(s.OfEarlierGist);
        Assert.True(s.MarksKeyPoint(2) && s.MarksAddition(3));
        Assert.False(s.MarksKeyPoint(3) || s.MarksAddition(2));
    }

    [Fact]
    public void A_skim_needs_a_mark_and_no_other_verdict_has_any()
    {
        Assert.Throws<ArgumentException>(() => Make(verdict: Verdict.Skim));
        Assert.Throws<ArgumentException>(() => Make(verdict: Verdict.Watch, marks: new JumpMark(JumpTarget.KeyPoint, 1)));
        Assert.Throws<ArgumentException>(() => Make(verdict: Verdict.Skip, marks: new JumpMark(JumpTarget.KeyPoint, 1)));
    }

    [Fact]
    public void Only_a_skip_can_be_a_close_call_and_a_reason_is_needed()
    {
        Assert.True(Make(verdict: Verdict.Skip, closeCall: true).CloseCall);
        Assert.Throws<ArgumentException>(() => Make(verdict: Verdict.Watch, closeCall: true));
        Assert.Throws<ArgumentException>(() => Make(reason: " "));
    }

    [Fact]
    public void The_current_one_is_the_newest_of_this_gist_and_never_one_of_an_earlier_gist()
    {
        Assert.Equal("01B", Suggestion.Current([Make("01A"), Make("01B"), Earlier("01C")])!.Id);
        Assert.Null(Suggestion.Current([Earlier("01C")]));
        Assert.Null(Suggestion.Current([]));
    }

    [Fact]
    public void A_taste_text_is_known_by_its_hash()
    {
        var text = TasteText.Create("I like it short.", isOwners: true, Now);

        Assert.Equal(TasteText.HashOf("I like it short."), text.Hash);
        Assert.Equal(64, text.Hash.Length);
        Assert.NotEqual(text.Hash, TasteText.HashOf("I like it long."));
        Assert.True(text.IsOwners);
        Assert.Equal(Now, text.CreatedAt);
        Assert.Throws<ArgumentException>(() => TasteText.Create(" ", true, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => TasteText.Create(new string('x', 4001), true, Now));
    }

    [Fact]
    public void The_default_description_is_general_and_fits_the_limit()
    {
        Assert.InRange(TasteText.Default.Length, 200, TasteText.MaxLength);
        Assert.Contains("- Skip when", TasteText.Default);
        Assert.DoesNotContain("http", TasteText.Default);
    }
}
