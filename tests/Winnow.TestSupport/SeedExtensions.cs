using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;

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
}
