namespace Winnow.Core.Tags;

/// <summary>A subject of a gist (specs/005-gist-tags/data-model.md). Two tags with the same <see cref="Key"/> are the same tag.</summary>
public sealed class GistTag
{
    private GistTag()
    {
    }

    public string GistItemId { get; private set; } = string.Empty;

    /// <summary>1 to <see cref="TagRules.MaxTags"/>, from the particular to the general.</summary>
    public int Ordinal { get; private set; }

    /// <summary>As shown, in lower case.</summary>
    public string Name { get; private set; } = string.Empty;

    public string Key { get; private set; } = string.Empty;

    /// <summary>Numbers the tags of a gist. One that breaks a rule of the data model is an error here: <see cref="TagRules"/> sorts them out before.</summary>
    internal static List<GistTag> For(string gistItemId, IReadOnlyList<string> names)
    {
        if (names.Count > TagRules.MaxTags)
        {
            throw new ArgumentException($"A gist has at most {TagRules.MaxTags} tags, not {names.Count}.", nameof(names));
        }

        // The tag itself stays out of the messages: they can end up in the log.
        if (names.Any(n => !TagRules.IsTag(n)))
        {
            throw new ArgumentException("A tag is too long, empty or not in its stored form.", nameof(names));
        }

        List<GistTag> tags = [.. names.Select((name, i) => new GistTag { GistItemId = gistItemId, Ordinal = i + 1, Name = name, Key = TagRules.KeyOf(name) })];
        return tags.DistinctBy(t => t.Key).Count() == tags.Count ? tags : throw new ArgumentException("A gist has the same tag twice.", nameof(names));
    }
}
