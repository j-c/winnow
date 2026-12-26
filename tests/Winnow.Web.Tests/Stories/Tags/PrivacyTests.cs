using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Tags;

/// <summary>Together, tags show what the owner is interested in (005 FR-025): they are never logged, and only their own step is told them.</summary>
public sealed class PrivacyTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public PrivacyTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<string> SubmitAsync(string video) => _app.SubmitDoneAsync(_browser, video, "A clip", "A summary.", Ct);

    [Fact]
    public async Task No_tag_is_in_the_log_whether_the_step_works_drops_some_or_fails()
    {
        await _app.SeedGistAsync("aaaaaaaaaaa", tags: ["secret library tag"], cancellationToken: Ct);
        _app.Llm.ReturnsTags("secret subject", "another secret of four words", "secret-subject", "video", "secret field");
        await SubmitAsync("bbbbbbbbbbb");
        _app.Llm.FailsTags(LlmErrorKind.InvalidOutput);
        await SubmitAsync("ccccccccccc");
        _app.Llm.ComputesTags((_, _) => throw new InvalidOperationException("unexpected"));
        var id = await SubmitAsync("ddddddddddd");
        _app.Llm.ReturnsTags("another secret of four words");
        await SubmitAsync("eeeeeeeeeee");
        await _browser.GetItemAsync(id, Ct);

        Assert.Contains("has 2 tags; 3 more were not usable", _app.Logs.All);
        Assert.Contains("Task tags for item", _app.Logs.All);
        Assert.Contains("failed unexpectedly", _app.Logs.All);
        Assert.DoesNotContain("secret", _app.Logs.All, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Tags_of_the_library_are_told_to_no_other_step()
    {
        var older = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], tags: ["secret subject"], cancellationToken: Ct);
        await _browser.RateAsync(older, "skip", Ct);
        await SubmitAsync("bbbbbbbbbbb");
        await _browser.SuggestAgainAsync(older, Ct);
        await _app.WaitForItemAsync(older, i => i.SuggestionState == SuggestionState.Ready, Ct);

        var others = _app.Llm.Requests.Where(r => r.Task != "tags").ToList();
        Assert.Equal(["gist", "verdict"], others.Select(r => r.Task).Distinct());
        Assert.All(others, r => Assert.DoesNotContain("secret", r.SystemPrompt + r.UserContent, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task The_owners_ratings_and_their_description_are_not_told_to_the_tag_step()
    {
        await _browser.DescribeAsync("Secret description", Ct);
        var older = await _app.SeedGistAsync("aaaaaaaaaaa", "Secret title", "Secret maker", additions: [], cancellationToken: Ct);
        await _browser.RateAsync(older, "skip", Ct, ["not_my_interest"], "Secret words");
        await SubmitAsync("bbbbbbbbbbb");

        var request = _app.Llm.Requests.Single(r => r.Task == "tags");
        Assert.DoesNotContain("secret", request.SystemPrompt + request.UserContent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("The Example Channel", request.UserContent);
        Assert.DoesNotContain("spoken sentence", request.UserContent);
    }

    [Fact]
    public async Task Ratings_the_check_and_the_export_have_no_tags()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], tags: ["secret subject"], cancellationToken: Ct);
        await _browser.RateAsync(id, "skip", Ct);

        foreach (var path in new[] { "ratings", "check", "export" })
        {
            Assert.DoesNotContain("secret subject", await _browser.GetStringAsync("/api/v1/taste/" + path, Ct));
        }
    }
}
