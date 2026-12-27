using System.Text.Json.Serialization;
using Winnow.Core.Gists;
using Winnow.Core.Llm;

namespace Winnow.Core.Tags;

/// <summary>Model output of the tag step (specs/005-gist-tags/contracts/tags-output.schema.json).</summary>
public sealed record TagsOutput([property: JsonPropertyName("tags")] IReadOnlyList<string> Tags);

/// <param name="Answer">What the model said, before <see cref="TagRules"/> look at it. Null when there is none; then <paramref name="Error"/> says why.</param>
public sealed record TagsResult(IReadOnlyList<string>? Answer, LlmError? Error);

/// <summary>Asks the model for the subjects of a finished gist. Once: a poor answer gives fewer tags or none, and no second call (005 FR-008).</summary>
public sealed class TagMaker(ILlmClient llm, ILlmTaskCatalog tasks)
{
    public const string TaskName = "tags";

    public async Task<TagsResult> MakeAsync(Gist gist, string? title, LibraryTags library, CancellationToken cancellationToken)
    {
        var request = new LlmRequest(
            TaskName,
            TagsPrompt.System,
            TagsPrompt.User(gist, title, library.For(gist, title)),
            PromptTemplates.Load(PromptTemplates.TagsSchema),
            gist.ItemId,
            tasks.Get(TaskName).MaxOutputTokens);
        var result = await llm.CompleteStructuredAsync<TagsOutput>(request, cancellationToken);
        if (result.Error is { Kind: LlmErrorKind.Cancelled })
        {
            throw new OperationCanceledException(cancellationToken);
        }

        return result.IsSuccess
            ? new TagsResult(result.Value!.Tags ?? [], null)
            : new TagsResult(null, result.Error ?? new LlmError(LlmErrorKind.InvalidOutput, "The model returned no content."));
    }
}
