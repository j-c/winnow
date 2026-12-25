using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>
/// Spec 003, the parts of US3 that need no ratings: the verdict is a step of its own and can be made again.
/// How a page shows it is tested in Winnow.E2E.Tests/Interface/US1_ReadTests.cs and US1_RateTests.cs.
/// </summary>
public sealed class US3_SuggestAgainTests : IDisposable
{
    private static readonly IReadOnlyList<Addition> Additions = [new(100, "an aside", AdditionKind.Filler), new(300, "a worked example", AdditionKind.Substance)];

    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US3_SuggestAgainTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Winnow.Web.Api.Contracts.Gist> GistAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!;

    /// <summary>The numbers of the key points that are worth jumping to.</summary>
    private static string Marks(Winnow.Web.Api.Contracts.Gist gist) => string.Join(' ', gist.KeyPoints.Index().Where(k => k.Item.WorthJumpingTo).Select(k => k.Index + 1));

    private Task<HttpResponseMessage> SuggestAgainAsync(string id) => _browser.SuggestAgainAsync(id, Ct);

    private async Task<string> StoredGistAsync(string id)
    {
        var gist = await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct);
        return JsonSerializer.Serialize(gist);
    }

    [Fact]
    public async Task US3_S2_A_new_suggestion_replaces_verdict_reason_and_marks_and_leaves_every_field_of_the_gist_alone()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, verdict: "skim", reason: "The old reason.", marks: ["K2"], cancellationToken: Ct);
        var before = await StoredGistAsync(id);
        Assert.Equal("2", Marks(await GistAsync(id)));
        _app.Llm.ReturnsVerdict("skip", "The new reason.");

        var response = await SuggestAgainAsync(id);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
        var gist = await GistAsync(id);
        Assert.Equal(("skip", "The new reason."), (gist.Suggestion!.Verdict, gist.Suggestion.Reason));
        Assert.Equal("", Marks(gist));
        Assert.Equal(before, await StoredGistAsync(id));
        Assert.Equal(["verdict"], _app.Llm.Requests.Select(r => r.Task));
    }

    [Fact]
    public async Task US3_S2_While_it_is_being_made_the_old_suggestion_stays_and_the_page_says_so()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, reason: "The old reason.", cancellationToken: Ct);
        using var gate = new ManualResetEventSlim(false);
        _app.Llm.ReturnsVerdictAfter(gate, "skip", "The new reason.");

        await SuggestAgainAsync(id);

        var waiting = await GistAsync(id);
        Assert.Equal(("pending", "The old reason."), (waiting.SuggestionState, waiting.Suggestion!.Reason));
        gate.Set();
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
        Assert.Equal(("ready", "The new reason."), ((await GistAsync(id)).SuggestionState, (await GistAsync(id)).Suggestion!.Reason));
    }

    [Fact]
    public async Task US3_S5_When_the_verdict_fails_the_gist_is_complete_with_a_note_and_can_be_judged_again()
    {
        _app.Captions.For("aaaaaaaaaaa", CaptionResult.Success(new CaptionContent(
            new VideoDetails("A clip", "A channel", null, 600, null, null), "en", Winnow.Core.Transcripts.TranscriptKind.Human,
            [.. Enumerable.Range(0, 60).Select(i => new Winnow.Core.Transcripts.TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i}"))])));
        _app.Llm.Returns(new GistOutput("The whole gist.", [new("one", 0, null), new("two", 200, null), new("three", 400, null)], "Anyone.", []));
        _app.Llm.FailsVerdict(LlmErrorKind.Unavailable, times: 3);
        var id = await _browser.SubmitLinkAsync("https://youtu.be/aaaaaaaaaaa", Ct).ItemIdAsync();

        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);
        var gist = await GistAsync(id);

        Assert.Equal("The whole gist.", gist.Tldr);
        Assert.Equal((null, "failed"), (gist.Suggestion, gist.SuggestionState));

        _app.Llm.ReturnsVerdict("watch", "Now it worked.");
        await SuggestAgainAsync(id);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);
        Assert.Equal("Now it worked.", (await GistAsync(id)).Suggestion!.Reason);
        Assert.Single(_app.Llm.Requests, r => r.Task == "gist");
    }

    [Fact]
    public async Task A_new_suggestion_that_fails_keeps_the_old_one_and_says_so()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, reason: "The old reason.", cancellationToken: Ct);
        _app.Llm.FailsVerdict(LlmErrorKind.InvalidOutput);

        await SuggestAgainAsync(id);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Failed, Ct);

        var gist = await GistAsync(id);
        Assert.Equal(("failed", "The old reason."), (gist.SuggestionState, gist.Suggestion!.Reason));
    }

    [Fact]
    public async Task US3_S7_A_close_call_is_marked_in_the_gist_and_in_the_library_with_what_speaks_for_watching()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, verdict: "skip", reason: "Little new, but the example is good.", closeCall: true, cancellationToken: Ct);
        await _app.SeedGistAsync("bbbbbbbbbbb", additions: Additions, verdict: "skip", reason: "Nothing new.", cancellationToken: Ct);

        var suggestion = (await GistAsync(id)).Suggestion!;

        Assert.Equal((true, "Little new, but the example is good."), (suggestion.CloseCall, suggestion.Reason));
        Assert.Equal([("skip", false), ("skip", true)], (await _browser.GetLibraryAsync(Ct)).Select(i => (i.Verdict, i.CloseCall)));
    }

    [Fact]
    public async Task US3_S8_A_skim_marks_the_key_points_worth_jumping_to()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, verdict: "skim", marks: ["K1", "K3"], cancellationToken: Ct);

        Assert.Equal("1 3", Marks(await GistAsync(id)));
    }

    [Fact]
    public async Task US2_S4_A_gist_from_before_gets_its_list_with_its_next_suggestion_and_stays_as_it_was_otherwise()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: null, reason: "The old reason.", cancellationToken: Ct);
        var before = (await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct))!;
        _app.Llm.Returns(new AdditionsOutput([new(300, "a worked example", "substance")])).ReturnsVerdict("watch", "The example.");

        await SuggestAgainAsync(id);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        var after = (await _app.Services.GetRequiredService<IItemRepository>().GetGistAsync(id, Ct))!;
        Assert.Equal("a worked example", Assert.Single(after.Additions!).What);
        Assert.Equivalent(new { before.Tldr, before.Audience, before.KeyPoints, before.UncoveredRanges, before.Model, before.CreatedAt }, after);
        Assert.Equal("The example.", (await GistAsync(id)).Suggestion!.Reason);
    }

    [Fact]
    public async Task Only_a_finished_gist_can_be_judged_again()
    {
        _app.Captions.For("fffffffffff", CaptionResult.Failed(FailureCode.NoCaptions, "none"));
        var failed = await _browser.SubmitLinkAsync("https://youtu.be/fffffffffff", Ct).ItemIdAsync();
        await _app.WaitForItemAsync(failed, i => i.Status == ItemStatus.Failed, Ct);

        Assert.Equal(HttpStatusCode.Conflict, (await SuggestAgainAsync(failed)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SuggestAgainAsync("01JD0000000000000000000000")).StatusCode);
    }
}
