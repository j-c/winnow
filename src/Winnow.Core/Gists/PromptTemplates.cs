using System.Text.RegularExpressions;

namespace Winnow.Core.Gists;

/// <summary>Prompt texts and output schemas, shipped inside the assembly so they are versioned with the code.</summary>
public static partial class PromptTemplates
{
    public const string GistSystem = "gist.system.txt";
    public const string GistUser = "gist.user.txt";
    public const string SectionSystem = "section-summary.system.txt";
    public const string GistSchema = "gist-output.schema.json";
    public const string SectionSchema = "section-summary.schema.json";
    public const string AdditionsSystem = "additions.system.txt";
    public const string AdditionsSchema = "additions-output.schema.json";
    public const string VerdictSystem = "verdict.system.txt";
    public const string VerdictSchema = "verdict-output.schema.json";
    public const string TagsSystem = "tags.system.txt";
    public const string TagsSchema = "tags-output.schema.json";
    public const string DefaultTaste = "taste-default.txt";

    public static string Load(string name)
    {
        var assembly = typeof(PromptTemplates).Assembly;
        var resource = $"Winnow.Core.Gists.Prompts.{name}";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded resource '{resource}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd('\n');
    }

    /// <summary>
    /// Replaces every <c>{{name}}</c> placeholder of the template; one without a value is an error. Values are put in as they are: braces
    /// in a video title or in the owner's own words are text and never placeholders.
    /// </summary>
    public static string Fill(string template, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(
            template,
            match => values.TryGetValue(match.Groups[1].Value, out var value)
                ? value
                : throw new InvalidOperationException($"Prompt placeholder {match.Value} has no value."));

    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex Placeholder();
}
