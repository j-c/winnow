using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Llm;

namespace Winnow.Core.Tags;

/// <param name="RetryDelays">How long to wait before each further try after a temporary provider error.</param>
public sealed record TagSettings(IReadOnlyList<TimeSpan> RetryDelays);

/// <summary>
/// Gives a finished gist its tags (005 FR-001 to FR-010). A gist is complete without them, so nothing that goes wrong here is ever more than
/// a line in the log, and that line never has a tag in it: together they show what the owner is interested in (FR-025).
/// </summary>
public sealed class TagService(IItemRepository items, TagMaker maker, TagSettings settings, TimeProvider time, ILogger<TagService> logger)
{
    /// <summary>A gist does not wait longer than this for its tags, with all tries (005 FR-008).</summary>
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(30);

    private readonly ProviderRetry _retry = new(settings.RetryDelays, time, logger);

    /// <summary>Makes the tags of a stored gist that has none, and stores them.</summary>
    public async Task MakeAsync(Item item, CancellationToken cancellationToken)
    {
        try
        {
            if (await items.GetGistAsync(item.Id, cancellationToken) is { Tags.Count: 0 } gist
                && await ProposeAsync(item, gist, cancellationToken) is { Count: > 0 } names)
            {
                gist.SetTags(names);
                await items.SaveTagsAsync(gist, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (await items.GetAsync(item.Id, CancellationToken.None) is null)
            {
                logger.LogInformation("Item {ItemId} was deleted while its tags were made", item.Id);
            }
            else
            {
                logger.LogError(ex, "The tags of item {ItemId} could not be stored", item.Id);
            }
        }
    }

    /// <returns>Up to five tags for the gist, which does not have to be stored. None when they could not be made in time or at all.</returns>
    public async Task<IReadOnlyList<string>> ProposeAsync(Item item, Gist gist, CancellationToken cancellationToken)
    {
        using var limit = new CancellationTokenSource(TimeLimit, time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            var library = await items.GetLibraryTagsAsync(item.Id, either.Token);
            var result = await _retry.RunAsync(
                item.Id, TagMaker.TaskName, () => maker.MakeAsync(gist, item.Title, library, either.Token), r => r.Error, either.Token);
            if (result.Answer is not { } answer)
            {
                return [];
            }

            var names = TagRules.Accept(answer);
            logger.LogInformation("Item {ItemId} has {Count} tags; {Dropped} more were not usable", item.Id, names.Count, answer.Count - names.Count);
            return library.Spell(names);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The step's own limit, and not a deleted item or a restart: the gist is finished without tags.
            logger.LogWarning("Task {Task} for item {ItemId} took longer than {Limit} and was given up", TagMaker.TaskName, item.Id, TimeLimit);
            return [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Task {Task} for item {ItemId} failed unexpectedly", TagMaker.TaskName, item.Id);
            return [];
        }
    }
}
