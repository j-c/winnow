using Winnow.Core.Search;

namespace Winnow.Core.Tests.Search;

/// <summary>What was typed, as words (matching.md, 2).</summary>
public class TypedWordsTests
{
    private static string Read(string? text) => string.Join(" | ", TypedWords.Read(text).Select(w => string.Join('.', w.Parts) + (w.IsWhole ? "!" : string.Empty)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(". - …")]
    [InlineData("\u200b")]
    public void Without_a_letter_or_a_digit_there_is_no_word(string? text) => Assert.Empty(TypedWords.Read(text));

    [Theory]
    [InlineData("rye bread", "rye | bread")]
    [InlineData("rye - bread", "rye | bread")]
    [InlineData("Wi-Fi at home", "wi.fi | at | home")]
    [InlineData("b.b.c.", "b.b.c")]
    public void Each_chunk_is_a_word_and_marks_alone_are_left_out(string text, string expected) => Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("b b c", "b.b.c")]
    [InlineData("b. b. c.", "b.b.c")]
    [InlineData("b - b c", "b.b.c")]
    [InlineData("the b b c news", "the | b.b.c! | news")]
    [InlineData("vitamin c d and k", "vitamin | c.d! | and | k")]
    public void Single_letters_that_follow_each_other_are_one_word(string text, string expected)
    {
        Assert.Equal(expected, Read(text));
        Assert.Contains(TypedWords.Read(text), w => w.Joined is "bbc" or "cd");
    }

    [Theory]
    [InlineData("b", "b")]
    [InlineData("b ", "b")]
    [InlineData("b bread", "b! | bread")]
    [InlineData("vitamin c", "vitamin | c")]
    [InlineData("5 tips", "5 | tips")]
    [InlineData("5 5", "5")]
    [InlineData("c# c", "c# | c")]
    [InlineData("料 理", "料 | 理")]
    public void A_single_letter_is_whole_when_another_word_follows_but_not_a_digit_or_a_sign_that_is_a_word(string text, string expected) =>
        Assert.Equal(expected, Read(text));

    [Theory]
    [InlineData("bread bread", "bread")]
    [InlineData("bread Bréad BREAD rye", "bread | rye")]
    [InlineData("a cat a", "a! | cat")]
    public void The_same_word_counts_once(string text, string expected) => Assert.Equal(expected, Read(text));

    [Fact]
    public void A_pasted_paragraph_is_read_as_a_whole()
    {
        var text = string.Join(' ', Enumerable.Range(0, 300).Select(n => "w" + n))[..TypedWords.MaxLength];

        Assert.Equal(text.Split(" ", StringSplitOptions.RemoveEmptyEntries).Length, TypedWords.Read(text).Count);
    }
}
