using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.Core.Transcripts;

namespace Winnow.TestSupport;

public static class SeedExtensions
{
    /// <summary>
    /// Puts finished items straight into the database (no processing), oldest first, titled <c>Seeded video NNNNNNN</c>
    /// with video IDs <c>seedNNNNNNN</c>. Returns the video IDs in the order they were added.
    /// </summary>
    public static async Task<IReadOnlyList<string>> SeedDoneItemsAsync(this WinnowAppFactory app, int count, int firstNumber = 1, CancellationToken cancellationToken = default)
    {
        var items = app.Services.GetRequiredService<IItemRepository>();
        var ids = app.Services.GetRequiredService<IIdGenerator>();
        List<string> videos = [];
        for (var i = 0; i < count; i++)
        {
            var number = (firstNumber + i).ToString("D7", System.Globalization.CultureInfo.InvariantCulture);
            var video = "seed" + number;
            var now = app.Time.GetUtcNow();
            var item = Item.Create(ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", now);
            item.Claim("seed", now.AddMinutes(5), now);
            item.SetVideoDetails(new VideoDetails($"Seeded video {number}", "Seed Channel", null, 60, null, null), now);
            item.BeginSummarising(now);
            item.Complete(now);
            await items.AddAsync(item, cancellationToken);
            videos.Add(video);
            app.Time.Advance(TimeSpan.FromMilliseconds(2));
        }

        return videos;
    }

    /// <summary>
    /// Puts one finished item with captions, a gist of three key points and (unless <paramref name="verdict"/> is null) a suggestion
    /// straight into the database. Returns its ID.
    /// </summary>
    /// <param name="additions">Null makes a gist from before spec 003.</param>
    /// <param name="fromBeforeTaste">The suggestion is one from before spec 003, which was made without what watching adds.</param>
    /// <param name="tags">None by default, like a gist from before spec 005.</param>
    /// <param name="marks">Labels as the model gives them: K1 is the first key point, A1 the first addition.</param>
    public static async Task<string> SeedGistAsync(
        this WinnowAppFactory app,
        string video,
        string title = "A seeded talk",
        string? channel = "Seed Channel",
        int? durationSeconds = 600,
        IReadOnlyList<Addition>? additions = null,
        string? verdict = "watch",
        string reason = "Because it is good.",
        bool closeCall = false,
        string[]? marks = null,
        string? quote = "seeded sentence number 0",
        IReadOnlyList<TimeRange>? missing = null,
        string captionLanguage = "en",
        TranscriptKind captionKind = TranscriptKind.Human,
        int captionLines = 60,
        bool fromBeforeTaste = false,
        string[]? tags = null,
        string audience = "Seed readers.",
        CancellationToken cancellationToken = default)
    {
        var items = app.Services.GetRequiredService<IItemRepository>();
        var ids = app.Services.GetRequiredService<IIdGenerator>();
        app.Time.Advance(TimeSpan.FromMilliseconds(2));
        var now = app.Time.GetUtcNow();
        var item = Item.Create(ids.NewId(), YouTubeVideoId.FromValue(video), $"https://youtu.be/{video}", now);
        item.Claim("seed", now.AddMinutes(5), now);
        item.SetVideoDetails(new VideoDetails(title, channel, channel is null ? null : "https://www.youtube.com/@seed", durationSeconds, null, null), now);
        item.BeginSummarising(now);
        item.Complete(now, hasSuggestion: verdict is not null);
        await items.AddAsync(item, cancellationToken);
        await items.SaveTranscriptAsync(
            Transcript.Create(item.Id, captionLanguage, captionKind, Enumerable.Range(0, captionLines).Select(i => new TranscriptSegment(i * 10, 10, $"seeded sentence number {i}"))), cancellationToken);
        var gist = Gist.Create(
            item.Id, "en", $"TL;DR of {title}.", audience, [new("First point", 0, quote), new("Second point", 200, null), new("Third point", 400, null)],
            missing ?? [], additions, "seed", "seed-model", now, 600);
        gist.SetTags(tags ?? []);
        await items.SaveGistAsync(gist, cancellationToken);
        if (verdict is not null)
        {
            var draft = new VerdictDraft(
                Enum.Parse<Verdict>(verdict, ignoreCase: true),
                reason,
                closeCall,
                [.. (marks ?? []).Select(m => new JumpMark(m[0] == 'K' ? JumpTarget.KeyPoint : JumpTarget.Addition, int.Parse(m[1..], System.Globalization.CultureInfo.InvariantCulture)))],
                "seed",
                "seed-model");
            var taste = TasteText.Create(TasteText.Default, isOwners: false, now);
            var suggestion = Suggestion.Create(ids.NewId(), item.Id, draft, taste.Hash, [], now);
            if (fromBeforeTaste)
            {
                typeof(Suggestion).GetProperty(nameof(Suggestion.WithAdditions))!.SetValue(suggestion, false);
            }

            await app.Services.GetRequiredService<ITasteRepository>().AddSuggestionAsync(suggestion, taste, cancellationToken);
        }

        return item.Id;
    }

    /// <summary>Lets the waits between the tries of a reprocessing pass, until it has failed for good.</summary>
    public static async Task<Item> WaitForFailedReprocessingAsync(this WinnowAppFactory app, string id, CancellationToken cancellationToken = default)
    {
        for (var tries = 1; ; tries++)
        {
            var item = await app.WaitForItemAsync(id, i => i.ReprocessState == ReprocessState.Failed || i.ReprocessAttempts == tries, cancellationToken);
            if (item.ReprocessState == ReprocessState.Failed)
            {
                return item;
            }

            app.Time.Advance(TimeSpan.FromMinutes(1));
        }
    }

    /// <summary>Waits until the condition holds for the stored item, and returns it.</summary>
    public static async Task<Item> WaitForItemAsync(this WinnowAppFactory app, string id, Func<Item, bool> condition, CancellationToken cancellationToken = default)
    {
        var items = app.Services.GetRequiredService<IItemRepository>();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            if (await items.GetAsync(id, cancellationToken) is { } item && condition(item))
            {
                return item;
            }

            await Task.Delay(25, cancellationToken);
        }

        throw new TimeoutException($"Item {id} never got into the expected state.");
    }
}
