using Winnow.Core.Gists;
using Winnow.Core.Items;

namespace Winnow.Core.Taste;

/// <summary>A rating with what it was given on, whether the gist is still in the library or was deleted and its rating kept.</summary>
/// <param name="Answered">The suggestion the owner answered; null when there was none.</param>
public sealed record RatedItem(Rating Rating, Item Item, Gist Gist, Suggestion? Answered);
