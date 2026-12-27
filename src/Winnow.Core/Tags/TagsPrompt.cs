using System.Text;
using Winnow.Core.Gists;

namespace Winnow.Core.Tags;

/// <summary>
/// What the tag step is given (specs/005-gist-tags/contracts/prompts.md): the title, the text of the finished gist and the tags of other gists.
/// Never the captions, the channel, the length, what watching adds, the verdict or anything about the owner.
/// </summary>
public static class TagsPrompt
{
    public static string System { get; } = PromptTemplates.Load(PromptTemplates.TagsSystem);

    /// <param name="library">The tags to show, in the order in which they are shown.</param>
    public static string User(Gist gist, string? title, IReadOnlyList<string> library)
    {
        var text = new StringBuilder("Tags in the library:\n").AppendJoin(", ", library.DefaultIfEmpty("(none yet)")).Append("\n\n");
        if (!string.IsNullOrWhiteSpace(title))
        {
            text.Append("Title: ").Append(title.Trim()).Append('\n');
        }

        text.Append("TL;DR: ").Append(gist.Tldr).Append("\nKey points:");
        foreach (var point in gist.KeyPoints)
        {
            text.Append("\n- ").Append(point.Text);
        }

        return text.ToString();
    }
}
