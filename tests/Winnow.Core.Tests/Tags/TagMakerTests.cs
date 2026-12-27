using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Tags;

/// <summary>What the tag step is given and how often it asks (specs/005-gist-tags/contracts/prompts.md).</summary>
public class TagMakerTests
{
    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 777);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Gist Gist(string language = "en") => Core.Gists.Gist.Create(
        "item-1", language, "How rye dough behaves.", "People who bake at home.", [new("Rye needs more water.", 0, "a spoken quote"), new("It rests for a day.", 100, null), new("It bakes long.", 200, null)],
        [new TimeRange(300, 400)], [new(150, "a look at the oven", AdditionKind.Substance)], "p", "m", DateTimeOffset.UnixEpoch, 600);

    private static LibraryTags Library(params string[] names) => new(names.Select(n => new TagCount(n, TagRules.KeyOf(n), 1)));

    private static async Task<LlmRequest> RequestAsync(string? title = "Rye bread at home", string language = "en", params string[] library)
    {
        var llm = new FakeLlmClient().ReturnsTags("rye bread");
        await new TagMaker(llm, new Catalog()).MakeAsync(Gist(language), title, Library(library), Ct);
        return Assert.Single(llm.Requests);
    }

    [Fact]
    public async Task The_request_has_the_title_the_text_of_the_gist_and_the_tags_of_the_library()
    {
        var request = await RequestAsync(library: ["cycling", "baking"]);

        Assert.Equal(("tags", "item-1", 777, null), (request.Task, request.ItemId, request.MaxOutputTokens, request.CheckId));
        Assert.Equal(
            "Tags in the library:\nbaking, cycling\n\nTitle: Rye bread at home\nTL;DR: How rye dough behaves.\n"
            + "Key points:\n- Rye needs more water.\n- It rests for a day.\n- It bakes long.",
            request.UserContent);
        Assert.Contains("\"tags\"", request.OutputSchemaJson);
    }

    [Fact]
    public async Task An_empty_library_and_an_unknown_title_are_no_problem()
    {
        Assert.StartsWith("Tags in the library:\n(none yet)\n\nTL;DR: ", (await RequestAsync(title: null)).UserContent);
        Assert.DoesNotContain("Title:", (await RequestAsync(title: " ")).UserContent);
    }

    [Fact]
    public async Task Nothing_else_about_the_video_or_the_owner_is_sent()
    {
        var request = await RequestAsync();

        // The whole user part is compared above. Neither part has the length, the quote, "Best for", what watching adds or a verdict.
        foreach (var other in new[] { "600", "a spoken quote", "People who bake at home", "a look at the oven", "skim", "rating", "300" })
        {
            Assert.DoesNotContain(other, request.SystemPrompt + request.UserContent, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public async Task Tags_are_asked_for_in_English_whatever_the_language_of_the_gist_is(string language)
    {
        var request = await RequestAsync(language: language);

        Assert.Contains("in English, in lower case also for names and abbreviations", request.SystemPrompt);
        Assert.DoesNotContain("German", request.SystemPrompt + request.UserContent);
        Assert.DoesNotContain("{{", request.SystemPrompt);
    }

    [Fact]
    public async Task Braces_in_a_title_are_text()
    {
        Assert.Contains("Title: Using {{gist_language}} in templates\n", (await RequestAsync(title: "Using {{gist_language}} in templates")).UserContent);
    }

    [Fact]
    public void The_prompt_is_the_one_of_the_contract()
    {
        var contract = File.ReadAllText(Path.Combine(RepoPaths.Root, "specs", "005-gist-tags", "contracts", "prompts.md"));

        Assert.Contains(Words(TagsPrompt.System), Words(contract), StringComparison.Ordinal);

        static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    [Theory]
    [InlineData((object)new[] { "video", "" })]
    [InlineData((object)new string[0])]
    public async Task A_poor_answer_is_not_asked_for_again(string[] answer)
    {
        var llm = new FakeLlmClient().ReturnsTags(answer);

        var result = await new TagMaker(llm, new Catalog()).MakeAsync(Gist(), null, Library(), Ct);

        Assert.Equal(answer, result.Answer);
        Assert.Single(llm.Requests);
    }

    [Fact]
    public async Task An_error_is_handed_on_and_a_cancelled_call_is_a_cancellation()
    {
        var failing = new FakeLlmClient().FailsTags(LlmErrorKind.Unavailable);
        var result = await new TagMaker(failing, new Catalog()).MakeAsync(Gist(), null, Library(), Ct);
        Assert.Equal((null, LlmErrorKind.Unavailable), (result.Answer, result.Error!.Kind));
        Assert.Single(failing.Requests);

        var cancelled = new FakeLlmClient().FailsTags(LlmErrorKind.Cancelled);
        await Assert.ThrowsAsync<OperationCanceledException>(() => new TagMaker(cancelled, new Catalog()).MakeAsync(Gist(), null, Library(), Ct));
    }

    [Fact]
    public async Task An_answer_without_the_field_is_an_answer_without_tags()
    {
        var llm = new FakeLlmClient().ReturnsTags((string[])null!);

        Assert.Empty((await new TagMaker(llm, new Catalog()).MakeAsync(Gist(), null, Library(), Ct)).Answer!);
    }
}
