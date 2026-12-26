using Winnow.Core.Items;

namespace Winnow.Core.Abstractions;

/// <summary>Runs one claimed item to its end. A seam so the worker can be tested without the whole pipeline.</summary>
public interface IItemProcessor
{
    Task ProcessAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Makes the suggestion of a finished item again (003 FR-017).</summary>
    Task SuggestAgainAsync(Item item, CancellationToken cancellationToken);

    /// <summary>Makes the whole gist of a finished item again (005 FR-019).</summary>
    Task ReprocessAsync(Item item, CancellationToken cancellationToken);
}
