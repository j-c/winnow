using System.Globalization;

namespace Winnow.Core.Gists;

/// <summary>How a language is named in a prompt: its English name with the code, or only the code when it is not a known one.</summary>
public static class LanguageNames
{
    public static string For(string code)
    {
        try
        {
            return $"{CultureInfo.GetCultureInfo(code).EnglishName} ({code})";
        }
        catch (CultureNotFoundException)
        {
            return code;
        }
    }
}
