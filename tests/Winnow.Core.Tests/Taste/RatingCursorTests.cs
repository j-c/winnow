using Winnow.Core.Taste;

namespace Winnow.Core.Tests.Taste;

public class RatingCursorTests
{
    private const string Id = "01JD0000000000000000000000";

    [Fact]
    public void A_marker_round_trips()
    {
        var cursor = new RatingCursor(new DateTimeOffset(2026, 12, 22, 10, 11, 12, 345, TimeSpan.Zero), Id);

        Assert.True(RatingCursor.TryDecode(cursor.Encode(), out var decoded));
        Assert.Equal(cursor, decoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("r2.639000000000000000." + Id)]
    [InlineData("r1.x." + Id)]
    [InlineData("r1.-5." + Id)]
    [InlineData("r1.9223372036854775807." + Id)]
    [InlineData("r1.99999999999999999999." + Id)]
    [InlineData("r1.639000000000000000.short")]
    [InlineData("r1.639000000000000000.01JD000000000000000000000'")]
    [InlineData("r1.639000000000000000." + Id + ".more")]
    public void Anything_else_is_refused(string? text)
    {
        Assert.False(RatingCursor.TryDecode(text, out var cursor));
        Assert.Null(cursor);
    }
}
