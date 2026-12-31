using Winnow.Core.Gists;
using Winnow.Core.Items;

namespace Winnow.Core.Abstractions;

/// <summary>
/// What the texts of an item depend on. If a part of it differs, they are read again, so whatever changes a title, a channel, a gist or its
/// tags has to change one of these. For a finished item that is <see cref="Item.UpdatedAt"/>.
/// </summary>
/// <param name="HasAdditions">What watching adds can be written later for an old gist, which changes no time.</param>
public sealed record ItemState(string Id, ItemStatus Status, DateTimeOffset UpdatedAt, bool HasAdditions);

/// <summary>The texts of an item. Which of them are searched is for <c>SearchedText</c> to say.</summary>
public sealed record ItemTexts(string Id, string? Title, string? ChannelName, GistTexts? Gist);

public sealed record GistTexts(string Tldr, IReadOnlyList<KeyPointTexts> KeyPoints, IReadOnlyList<Addition>? Additions, IReadOnlyList<TagText> Tags);

public sealed record KeyPointTexts(string Text, string? Quote);

public sealed record TagText(string Name, string Key);

/// <summary>Reads the library for the search. Every database gives the same, because it decides nothing (009 FR-023).</summary>
public interface ISearchSource
{
    /// <summary>The state of every item that is not deleted, in any order.</summary>
    Task<IReadOnlyList<ItemState>> GetStatesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The verdict of each gist that has one: the owner's, or else the one that is suggested for the gist it has now. An item that is not
    /// finished may be among them, but its row shows none. They change without the state of the item, so nobody keeps them.
    /// </summary>
    Task<IReadOnlyDictionary<string, Verdict>> GetVerdictsAsync(CancellationToken cancellationToken);

    /// <summary>The texts of these items, in any order. One that is gone is missing.</summary>
    Task<IReadOnlyList<ItemTexts>> ReadAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken);
}
