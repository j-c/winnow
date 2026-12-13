
namespace Winnow.Core.Gists;

/// <summary>Prompt texts and output schemas, shipped inside the assembly so they are versioned with the code.</summary>
public static class PromptTemplates
{
    public const string GistSystem = "gist.system.txt";
    public const string GistUser = "gist.user.txt";
    public const string SectionSystem = "section-summary.system.txt";
    public const string GistSchema = "gist-output.schema.json";
    public const string SectionSchema = "section-summary.schema.json";

    public static string Load(string name)
    {
        var assembly = typeof(PromptTemplates).Assembly;
        var resource = $"Winnow.Core.Gists.Prompts.{name}";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded resource '{resource}' is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd('\n');
    }

    /// <summary>Replaces every <c>{{name}}</c> placeholder; a placeholder without a value is an error.</summary>
    public static string Fill(string template, IReadOnlyDictionary<string, string> values)
    {
        var result = template;
        foreach (var (key, value) in values)
        {
            result = result.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }

        var unfilled = result.IndexOf("{{", StringComparison.Ordinal);
        if (unfilled >= 0)
        {
            var end = result.IndexOf("}}", unfilled, StringComparison.Ordinal);
            throw new InvalidOperationException($"Prompt placeholder {result[unfilled..(end < 0 ? result.Length : end + 2)]} has no value.");
        }

        return result;
    }
}
