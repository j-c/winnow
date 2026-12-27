using System.Net.Http.Json;
using Winnow.Web.Api.Contracts;

namespace Winnow.TestSupport;

/// <summary>What the owner does with a gist and with their taste, as the page sends it.</summary>
public static class TasteBrowser
{
    /// <param name="suggestionId">The suggestion that was on the screen.</param>
    public static Task<HttpResponseMessage> RateAsync(
        this HttpClient browser, string id, string verdict, CancellationToken cancellationToken, string[]? reasons = null, string? words = null, string? suggestionId = null) =>
        browser.CallAsync(HttpMethod.Put, $"/items/{id}/rating", new { verdict, reasons = reasons ?? [], words, suggestionId }, cancellationToken);

    public static Task<HttpResponseMessage> RemoveRatingAsync(this HttpClient browser, string id, CancellationToken cancellationToken) =>
        browser.CallAsync(HttpMethod.Delete, $"/items/{id}/rating", cancellationToken: cancellationToken);

    /// <summary>Opening the video does this, and the box beside it does and undoes it.</summary>
    public static Task<HttpResponseMessage> SetWatchedAsync(this HttpClient browser, string id, bool watched, CancellationToken cancellationToken) =>
        browser.CallAsync(watched ? HttpMethod.Put : HttpMethod.Delete, $"/items/{id}/watched", cancellationToken: cancellationToken);

    public static Task<HttpResponseMessage> SuggestAgainAsync(this HttpClient browser, string id, CancellationToken cancellationToken) =>
        browser.CallAsync(HttpMethod.Post, $"/items/{id}/suggestion", cancellationToken: cancellationToken);

    public static Task<HttpResponseMessage> ReprocessAsync(this HttpClient browser, string id, CancellationToken cancellationToken) =>
        browser.CallAsync(HttpMethod.Post, $"/items/{id}/reprocess", cancellationToken: cancellationToken);

    public static Task<HttpResponseMessage> DeleteGistAsync(this HttpClient browser, string id, CancellationToken cancellationToken, bool forgetRating = false) =>
        browser.CallAsync(HttpMethod.Delete, $"/items/{id}?forgetRating={(forgetRating ? "true" : "false")}", cancellationToken: cancellationToken);

    public static Task<HttpResponseMessage> DescribeAsync(this HttpClient browser, string text, CancellationToken cancellationToken) =>
        browser.CallAsync(HttpMethod.Put, "/taste/description", new { text }, cancellationToken);

    public static async Task<Description> GetDescriptionAsync(this HttpClient browser, CancellationToken cancellationToken) =>
        (await browser.GetFromJsonAsync<Description>("/api/v1/taste/description", cancellationToken))!;

    public static async Task<RatingPage> GetRatingsAsync(this HttpClient browser, CancellationToken cancellationToken, string? cursor = null) =>
        (await browser.GetFromJsonAsync<RatingPage>("/api/v1/taste/ratings" + (cursor is null ? "" : "?cursor=" + Uri.EscapeDataString(cursor)), cancellationToken))!;

    public static async Task<TasteCheckStatus> GetCheckAsync(this HttpClient browser, CancellationToken cancellationToken) =>
        (await browser.GetFromJsonAsync<TasteCheckStatus>("/api/v1/taste/check", cancellationToken))!;
}
