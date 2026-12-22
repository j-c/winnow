using Microsoft.EntityFrameworkCore;
using Winnow.Core.Abstractions;
using Winnow.Core.Taste;

namespace Winnow.Infrastructure.Persistence;

public sealed class TasteRepository(IDbContextFactory<WinnowDbContext> factory) : ITasteRepository
{
    public async Task AddSuggestionAsync(Suggestion suggestion, TasteText taste, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Suggestions.Add(suggestion);
        await db.SaveChangesAsync(cancellationToken);
        await KeepTasteTextAsync(taste, cancellationToken);
    }

    public async Task<Suggestion?> GetSuggestionAsync(string itemId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Suggestions.AsNoTracking()
            .Where(s => s.ItemId == itemId && !s.OfEarlierGist)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Suggestion>> GetSuggestionsAsync(IReadOnlyCollection<string> itemIds, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var found = await db.Suggestions.AsNoTracking().Where(s => itemIds.Contains(s.ItemId)).ToListAsync(cancellationToken);
        return found.GroupBy(s => s.ItemId)
            .Select(Suggestion.Current)
            .OfType<Suggestion>()
            .ToDictionary(s => s.ItemId);
    }

    public async Task<TasteText?> GetTasteTextAsync(string hash, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.TasteTexts.AsNoTracking().SingleOrDefaultAsync(t => t.Hash == hash, cancellationToken);
    }

    /// <summary>Keeps each text once. Two workers may store the same one at the same moment; then the other one has done the work.</summary>
    private async Task KeepTasteTextAsync(TasteText taste, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        if (await db.TasteTexts.AnyAsync(t => t.Hash == taste.Hash, cancellationToken))
        {
            return;
        }

        db.TasteTexts.Add(taste);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (db.TasteTexts.AsNoTracking().Any(t => t.Hash == taste.Hash))
        {
        }
    }
}
