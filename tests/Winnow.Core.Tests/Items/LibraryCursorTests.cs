using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

public sealed class LibraryCursorTests
{
    private const string Id = "01KABCDEFGHJKMNPQRSTVWXYZ0";

    [Fact]
    public void A_cursor_round_trips_to_the_item_it_was_made_from()
    {
        var cursor = LibraryCursor.Encode(Id);

        Assert.True(LibraryCursor.TryDecode(cursor, out var decoded));
        Assert.Equal(Id, decoded);
    }

    [Fact]
    public void A_cursor_is_stable_and_opaque()
    {
        Assert.Equal(LibraryCursor.Encode(Id), LibraryCursor.Encode(Id));
        Assert.DoesNotContain(Id, LibraryCursor.Encode(Id));
        Assert.Matches("^[A-Za-z0-9_-]+$", LibraryCursor.Encode(Id));
    }

    [Fact]
    public void Cursors_do_not_sort_the_library_themselves_so_newest_first_is_by_id()
    {
        // Items are ordered by ID descending; the cursor only marks where to continue.
        var older = "01KAAAAAAAAAAAAAAAAAAAAAAA";
        var newer = "01KZZZZZZZZZZZZZZZZZZZZZZZ";
        Assert.True(string.CompareOrdinal(newer, older) > 0);
        Assert.NotEqual(LibraryCursor.Encode(newer), LibraryCursor.Encode(older));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-cursor")]
    [InlineData("!!!!")]
    [InlineData("MDFLQUJDREVGR0hKS01OUFFSU1RWV1haWDA")] // base64 of a bare ID, without the marker
    public void Anything_else_is_rejected(string? cursor) => Assert.False(LibraryCursor.TryDecode(cursor, out _));

    [Fact]
    public void A_cursor_with_a_wrong_length_or_alphabet_is_rejected()
    {
        var valid = LibraryCursor.Encode(Id);
        var tooLong = new string('A', 200);
        var lowercase = LibraryCursor.Encode(Id.ToLowerInvariant());

        Assert.False(LibraryCursor.TryDecode(tooLong, out _));
        Assert.False(LibraryCursor.TryDecode(valid[..^2], out _));
        Assert.False(LibraryCursor.TryDecode(lowercase, out _));
    }

    [Fact]
    public void An_empty_item_id_cannot_be_encoded() => Assert.Throws<ArgumentException>(() => LibraryCursor.Encode(" "));
}
