using System.Text.RegularExpressions;

namespace Winnow.Core.Transcripts;

/// <summary>Counts spoken words, ignoring sound tags like [Music] and music notes.</summary>
internal static partial class SpeechWords
{
    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex SoundTag();

    public static int Count(string text)
    {
        var cleaned = SoundTag().Replace(text, " ");
        var count = 0;
        var inWord = false;
        foreach (var ch in cleaned)
        {
            if (IsUnspacedScript(ch))
            {
                // Han and kana are not separated by spaces, so each character stands in for a word.
                count++;
                inWord = false;
            }
            else if (char.IsLetterOrDigit(ch))
            {
                if (!inWord)
                {
                    count++;
                    inWord = true;
                }
            }
            else if (!(ch is '\'' or '’' or '-') || !inWord)
            {
                inWord = false;
            }
        }

        return count;
    }

    private static bool IsUnspacedScript(char ch) => ch is >= '぀' and <= 'ヿ' or >= '㐀' and <= '鿿';
}
