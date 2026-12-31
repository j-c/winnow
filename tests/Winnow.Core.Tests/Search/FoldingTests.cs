using System.Globalization;
using Winnow.Core.Search;

namespace Winnow.Core.Tests.Search;

/// <summary>How a text and what was typed are prepared (specs/009-library-search/contracts/matching.md, 1).</summary>
public class FoldingTests
{
    private static string Words(string text) => string.Join(" | ", Folding.Read(text).Select(c => string.Join(' ', c.Parts.Select(p => p.Word))));

    [Theory]
    [InlineData("B.B.C.", "b b c", "bbc")]
    [InlineData("Wi-Fi", "wi fi", "wifi")]
    [InlineData("1,000", "1 000", "1000")]
    [InlineData("don't", "don t", "dont")]
    [InlineData("C#", "c#", null)]
    [InlineData("C++", "c++", null)]
    [InlineData("Smørrebrød", "smorrebrod", null)]
    [InlineData("C#-Tutorial", "c# tutorial", "ctutorial")]
    public void A_chunk_has_its_parts_and_their_joined_form(string text, string parts, string? joined)
    {
        var chunk = Assert.Single(Folding.Read(text));

        Assert.Equal(parts, string.Join(' ', chunk.Parts.Select(p => p.Word)));
        Assert.Equal(joined, chunk.Joined);
    }

    [Theory]
    [InlineData("Crème brûlée", "creme | brulee")]
    [InlineData("  two\u00a0spaces\tand\nmore ", "two | spaces | and | more")]
    [InlineData("- … !", "")]
    [InlineData("", "")]
    [InlineData("a – b", "a | b")]
    public void Spaces_of_every_kind_cut_chunks_and_a_chunk_of_marks_is_none(string text, string expected) => Assert.Equal(expected, Words(text));

    [Theory]
    [InlineData("ß", "ss")]
    [InlineData("ẞ", "ss")]
    [InlineData("æ", "ae")]
    [InlineData("Œ", "oe")]
    [InlineData("ø", "o")]
    [InlineData("đ", "d")]
    [InlineData("Ð", "d")]
    [InlineData("þ", "th")]
    [InlineData("ł", "l")]
    [InlineData("ı", "i")]
    [InlineData("İ", "i")]
    [InlineData("ħ", "h")]
    [InlineData("ŧ", "t")]
    [InlineData("ς", "σ")]
    [InlineData("Σ", "σ")]
    public void Letters_that_Unicode_does_not_take_apart_have_a_plain_form(string letter, string plain) => Assert.Equal(plain, Words(letter));

    [Theory]
    [InlineData("1+1", "1 1")]
    [InlineData("#5", "5")]
    [InlineData("c# #c", "c# | c")]
    [InlineData("g++, c", "g++ | c")]
    [InlineData("salt+pepper", "salt+ pepper")]
    [InlineData("c+#", "c+#")]
    public void Plus_and_number_sign_stay_only_behind_a_letter(string text, string expected) => Assert.Equal(expected, Words(text));

    [Theory]
    [InlineData("co\u00adoperate", "cooperate")]
    [InlineData("ze\u200bro", "zero")]
    [InlineData("\ufeffbread", "bread")]
    [InlineData("bre\u0007ad", "bread")]
    [InlineData("e\u0301te\u0301", "ete")]
    public void What_cannot_be_seen_is_ignored(string text, string expected) => Assert.Equal(expected, Words(text));

    [Theory]
    [InlineData("a\ufffeb", "a b")]
    [InlineData("a\ud800b", "a b")]
    [InlineData("a\ufffdb", "a b")]
    [InlineData("🍞bread", "bread")]
    [InlineData("Hawaiʻi", "hawai i")]
    public void What_is_no_letter_and_no_digit_cuts_even_if_it_is_broken(string text, string expected) => Assert.Equal(expected, Words(text));

    [Fact]
    public void Each_part_knows_where_it_stands_in_the_text()
    {
        const string text = "🍞 Crème brûlée, B.B.C.";

        Assert.Equal(["Crème", "brûlée", "B", "B", "C"], Folding.Read(text).SelectMany(c => c.Parts).Select(p => text[p.Start..p.End]));
        Assert.Equal("e\u0301te\u0301", "(e\u0301te\u0301)"[Folding.Read("(e\u0301te\u0301)")[0].Parts[0].Start..Folding.Read("(e\u0301te\u0301)")[0].Parts[0].End]);
    }

    [Fact]
    public void The_language_of_the_system_changes_nothing()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal("isparta | istanbul | title", Words("ISPARTA İstanbul TITLE"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
