using Winnow.Core.Items;

namespace Winnow.Core.Tests.Items;

public sealed class FailureMessagesTests
{
    public static TheoryData<FailureCode> AllCodes() => [.. Enum.GetValues<FailureCode>()];

    [Theory]
    [MemberData(nameof(AllCodes))]
    public void Every_code_has_a_specific_plain_language_message(FailureCode code)
    {
        var message = FailureMessages.For(code);

        Assert.False(string.IsNullOrWhiteSpace(message));
        Assert.EndsWith(".", message);
        Assert.InRange(message.Length, 30, 200);
        Assert.DoesNotContain("exception", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(code.ToString(), message);
        Assert.DoesNotContain(code.ToWireName(), message);
    }

    [Fact]
    public void No_two_codes_share_a_message() =>
        Assert.Equal(Enum.GetValues<FailureCode>().Length, Enum.GetValues<FailureCode>().Select(FailureMessages.For).Distinct().Count());

    [Fact]
    public void An_unknown_code_is_a_programming_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FailureMessages.For((FailureCode)999));
}
