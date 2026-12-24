using Winnow.Core.Abstractions;

namespace Winnow.Core.Taste;

/// <param name="Text">What verdicts are made with now.</param>
/// <param name="DefaultChanged">The default that comes with Winnow is another one than when the owner wrote theirs (003 FR-025).</param>
/// <param name="UpdatedAt">Null while the default is in use.</param>
public sealed record CurrentTaste(string Text, bool IsDefault, string DefaultText, bool DefaultChanged, DateTimeOffset? UpdatedAt)
{
    public string Hash { get; } = TasteText.HashOf(Text);
}

/// <summary>Reads, saves and resets the description. A change counts from the next verdict on (003 FR-024).</summary>
public sealed class TasteDescriptionService(ITasteRepository taste, TimeProvider time, string? defaultText = null)
{
    private readonly string _default = defaultText ?? TasteText.Default;

    public async Task<CurrentTaste> GetAsync(CancellationToken cancellationToken) =>
        await taste.GetDescriptionAsync(cancellationToken) is { } own
            ? new CurrentTaste(own.Text, false, _default, own.EditedFromDefaultHash != TasteText.HashOf(_default), own.UpdatedAt)
            : new CurrentTaste(_default, true, _default, false, null);

    /// <returns>False when the text is blank or too long: then nothing is saved.</returns>
    public async Task<bool> SaveAsync(string? text, CancellationToken cancellationToken)
    {
        // Browsers send line breaks as CR LF.
        var clean = text?.ReplaceLineEndings("\n").Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > TasteText.MaxLength)
        {
            return false;
        }

        await taste.SaveDescriptionAsync(TasteDescription.Create(clean, _default, time.GetUtcNow()), cancellationToken);
        return true;
    }

    /// <summary>Back to the default. What the owner wrote is deleted everywhere, also from the suggestions that were made with it.</summary>
    public Task ResetAsync(CancellationToken cancellationToken) => taste.DeleteDescriptionAsync(cancellationToken);
}
