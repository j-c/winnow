namespace Winnow.Core.Tests;

public sealed class BrokenTests
{
    [Fact]
    public void Fails_on_purpose() => Assert.Equal("expected", "actual");
}
