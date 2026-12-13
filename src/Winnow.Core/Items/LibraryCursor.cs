using System.Text;

namespace Winnow.Core.Items;

/// <summary>
/// The opaque page marker for the library (FR-021): the ID of the last item on the page, wrapped so callers cannot depend
/// on it. Items are listed newest first by ID, so "older than this ID" is stable while new items arrive.
/// </summary>
public static class LibraryCursor
{
    public const int DefaultPageSize = 20;
    private const string Prefix = "i1.";

    public static string Encode(string lastItemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lastItemId);
        return Base64Url(Encoding.UTF8.GetBytes(Prefix + lastItemId));
    }

    /// <summary>False for anything this class did not produce.</summary>
    public static bool TryDecode(string? cursor, out string lastItemId)
    {
        lastItemId = string.Empty;
        if (string.IsNullOrEmpty(cursor) || cursor.Length > 128)
        {
            return false;
        }

        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '=');
            var text = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            if (!text.StartsWith(Prefix, StringComparison.Ordinal) || text.Length != Prefix.Length + Ids.UlidLength)
            {
                return false;
            }

            var id = text[Prefix.Length..];
            if (!id.All(Ids.IsUlidCharacter))
            {
                return false;
            }

            lastItemId = id;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static class Ids
    {
        public const int UlidLength = 26;

        /// <summary>Crockford base32: digits and letters except I, L, O, U.</summary>
        public static bool IsUlidCharacter(char c) => c is >= '0' and <= '9' or (>= 'A' and <= 'Z' and not 'I' and not 'L' and not 'O' and not 'U');
    }
}
