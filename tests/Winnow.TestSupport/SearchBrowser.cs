using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Infrastructure.Persistence;
using Winnow.Web.Api.Contracts;

namespace Winnow.TestSupport;

/// <summary>Searching through the API, as the page does it (009).</summary>
public static class SearchBrowser
{
    /// <summary>Puts invented gists straight into the database, oldest first. Returns their IDs in the same order.</summary>
    public static Task<IReadOnlyList<string>> StoreAsync(this WinnowAppFactory app, IEnumerable<InventedGist> gists, int firstNumber = 1, CancellationToken cancellationToken = default) =>
        InventedLibrary.StoreAsync(app.Services.GetRequiredService<IDbContextFactory<WinnowDbContext>>(), gists, firstNumber, cancellationToken);

    /// <param name="search">The body: an object with the fields of the contract that are wanted.</param>
    public static async Task<ItemsFound> SearchAsync(this HttpClient browser, object search, CancellationToken cancellationToken = default)
    {
        var response = await browser.CallAsync(HttpMethod.Post, "/items/search", search, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ItemsFound>(cancellationToken))!;
    }
}
