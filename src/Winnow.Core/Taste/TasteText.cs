using System.Security.Cryptography;
using System.Text;
using Winnow.Core.Gists;

namespace Winnow.Core.Taste;

/// <summary>
/// A taste description that verdicts were made with, kept by its hash (003 research R12). The hash answers whether the description has
/// changed since, also after the text itself was deleted by a reset.
/// </summary>
public sealed class TasteText
{
    public const int MaxLength = 4000;

    private static readonly Lazy<string> DefaultDescription = new(() => PromptTemplates.Load(PromptTemplates.DefaultTaste));

    private TasteText()
    {
    }

    public string Hash { get; private set; } = string.Empty;

    public string Text { get; private set; } = string.Empty;

    /// <summary>The owner wrote it. Such texts are deleted when the owner resets the description.</summary>
    public bool IsOwners { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The description that comes with Winnow: general, and nobody's own (003 FR-036).</summary>
    public static string Default => DefaultDescription.Value;

    public static TasteText Create(string text, bool isOwners, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(text.Length, MaxLength);
        return new TasteText { Hash = HashOf(text), Text = text, IsOwners = isOwners, CreatedAt = now };
    }

    public static string HashOf(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
