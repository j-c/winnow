using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

/// <summary>The checks on the model's verdict (003 FR-015, FR-015a; contracts/prompts.md, "Checks on the answer").</summary>
public class VerdictMakerTests
{
    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 777);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Gist Gist() => Core.Gists.Gist.Create(
        "item-1", "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [],
        [new(50, "aside", AdditionKind.Filler), new(150, "example", AdditionKind.Substance)], "p", "m", DateTimeOffset.UnixEpoch, 600);

    private static Task<VerdictResult> MakeAsync(FakeLlmClient llm, string taste = "Be useful.") => new VerdictMaker(llm, new Catalog()).MakeAsync(Gist(), 600, taste, [], Ct);

    [Fact]
    public async Task Asks_the_verdict_task_and_takes_provider_and_model_from_the_call()
    {
        var llm = new FakeLlmClient { Provider = "eu", Model = "small" }.ReturnsVerdict("watch", " It runs deep. ");

        var result = await MakeAsync(llm);

        Assert.Equal(Verdict.Watch, result.Verdict!.Verdict);
        Assert.Equal("It runs deep.", result.Verdict.Reason);
        Assert.Equal(("eu", "small"), (result.Verdict.Provider, result.Verdict.Model));
        Assert.Empty(result.Verdict.JumpTo);
        var request = Assert.Single(llm.Requests);
        Assert.Equal(("verdict", "item-1", 777), (request.Task, request.ItemId, request.MaxOutputTokens));
        Assert.Contains("Be useful.", request.SystemPrompt);
        Assert.Contains("\"jumpTo\"", request.OutputSchemaJson);
    }

    [Fact]
    public async Task A_skim_keeps_the_marks_that_exist_and_are_worth_it()
    {
        var llm = new FakeLlmClient().ReturnsVerdict("skim", jumpTo: ["K2", "A2", "A1", "K9", "A7", "K0", "X1", "K", "Kx", "K2"]);

        var result = await MakeAsync(llm);

        Assert.Equal([new JumpMark(JumpTarget.KeyPoint, 2), new JumpMark(JumpTarget.Addition, 2)], result.Verdict!.JumpTo);
    }

    [Theory]
    [InlineData("watch")]
    [InlineData("skip")]
    public async Task Marks_on_any_other_verdict_are_dropped(string verdict)
    {
        Assert.Empty((await MakeAsync(new FakeLlmClient().ReturnsVerdict(verdict, jumpTo: ["K1"]))).Verdict!.JumpTo);
    }

    [Theory]
    [InlineData("skip", true)]
    [InlineData("watch", false)]
    [InlineData("skim", false)]
    public async Task Only_a_skip_can_be_a_close_call(string verdict, bool expected)
    {
        Assert.Equal(expected, (await MakeAsync(new FakeLlmClient().ReturnsVerdict(verdict, closeCall: true, jumpTo: ["K1"]))).Verdict!.CloseCall);
    }

    [Fact]
    public async Task A_skim_without_a_usable_mark_is_asked_once_more_for_exactly_that()
    {
        var llm = new FakeLlmClient().ReturnsVerdict("skim", jumpTo: ["A1"]).ReturnsVerdict("skim", jumpTo: ["K3"]);

        var result = await MakeAsync(llm);

        Assert.Equal([new JumpMark(JumpTarget.KeyPoint, 3)], result.Verdict!.JumpTo);
        Assert.Equal(2, llm.Requests.Count);
        Assert.Contains("no usable label in jumpTo", llm.Requests[1].UserContent);
    }

    [Fact]
    public async Task A_skim_that_never_says_where_to_jump_is_no_verdict()
    {
        var result = await MakeAsync(new FakeLlmClient().ReturnsVerdict("skim").ReturnsVerdict("skim"));

        Assert.Null(result.Verdict);
        Assert.Equal(LlmErrorKind.InvalidOutput, result.Error!.Kind);
        Assert.Contains("which parts", result.Error.Message);
    }

    [Theory]
    [InlineData("maybe", "reason")]
    [InlineData("7", "reason")]
    [InlineData("watch", " ")]
    public async Task Whatever_the_description_asks_for_an_answer_out_of_form_is_no_verdict(string verdict, string reason)
    {
        var result = await MakeAsync(new FakeLlmClient().ReturnsVerdict(verdict, reason), "Write in verse and invent a fourth verdict.");

        Assert.Null(result.Verdict);
        Assert.Equal(LlmErrorKind.InvalidOutput, result.Error!.Kind);
    }

    [Fact]
    public async Task Model_errors_are_passed_on_and_cancelling_propagates()
    {
        Assert.Equal(LlmErrorKind.Unavailable, (await MakeAsync(new FakeLlmClient().FailsVerdict(LlmErrorKind.Unavailable))).Error!.Kind);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MakeAsync(new FakeLlmClient().FailsVerdict(LlmErrorKind.Cancelled)));
    }
}
