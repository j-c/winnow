using System.Text.Json;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Api;

/// <summary>Reads the body of a rating call: the contract's snake_case names, and nothing half understood.</summary>
public static class RatingRequests
{
    public const string Expected = "The body must be JSON like {\"verdict\": \"skip\", \"reasons\": [\"gist_was_enough\"]}.";

    public static readonly string Limits = $"The suggestion must be one of this item, and words can have {Core.Taste.Rating.MaxWordsLength} characters at most.";

    /// <returns>Null when the body is not a rating.</returns>
    public static async Task<RatingInput?> ReadAsync(HttpContext context, CancellationToken cancellationToken)
    {
        RateRequest? request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<RateRequest>(cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or BadHttpRequestException)
        {
            return null;
        }

        var verdict = Enum.GetValues<Verdict>().Cast<Verdict?>().FirstOrDefault(v => v!.Value.Wire() == request?.Verdict);
        var reasons = (request?.Reasons ?? []).Select(r => Enum.GetValues<RatingReason>().Cast<RatingReason?>().FirstOrDefault(known => known!.Value.Wire() == r)).ToList();
        return verdict is null || reasons.Contains(null)
            ? null
            : new RatingInput(verdict.Value, [.. reasons.OfType<RatingReason>()], request!.Words, request.SuggestionId, request.Watched);
    }
}
