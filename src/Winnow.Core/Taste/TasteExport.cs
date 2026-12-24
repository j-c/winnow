using System.Text.Encodings.Web;
using System.Text.Json;
using Winnow.Core.Abstractions;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;

namespace Winnow.Core.Taste;

/// <summary>
/// Writes everything Winnow knows about the owner's taste into one JSON file that can be read without Winnow (003 FR-027,
/// contracts/taste-export.md). One rating at a time, because the captions of deleted gists can make the file large.
/// </summary>
public sealed class TasteExport(IItemRepository items, ITasteRepository taste, TasteDescriptionService description, TimeProvider time)
{
    public const int Version = 1;

    private static readonly JsonWriterOptions Options = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string FileName => $"winnow-taste-{time.GetUtcNow():yyyy-MM-dd}.json";

    public async Task WriteAsync(Stream output, CancellationToken cancellationToken)
    {
        await using var json = new Utf8JsonWriter(output, Options);
        var current = await description.GetAsync(cancellationToken);
        json.WriteStartObject();
        json.WriteString("format", "winnow-taste");
        json.WriteNumber("version", Version);
        json.WriteString("exportedAt", time.GetUtcNow());
        json.WriteStartObject("description");
        json.WriteString("text", current.Text);
        json.WriteBoolean("isDefault", current.IsDefault);
        Write(json, "updatedAt", current.UpdatedAt);
        json.WriteEndObject();
        json.WriteStartArray("ratings");
        foreach (var id in await taste.ListRatingIdsAsync(cancellationToken))
        {
            if ((await taste.ListRatedAsync([id], cancellationToken)).SingleOrDefault() is { } rated)
            {
                await WriteRatingAsync(json, rated, cancellationToken);
                await json.FlushAsync(cancellationToken);
            }
        }

        json.WriteEndArray();
        json.WriteEndObject();
        await json.FlushAsync(cancellationToken);
    }

    private async Task WriteRatingAsync(Utf8JsonWriter json, RatedItem rated, CancellationToken ct)
    {
        var (rating, item, gist, _) = rated;
        json.WriteStartObject();
        json.WriteString("id", rating.Id);
        json.WriteString("ratedAt", rating.RatedAt);
        json.WriteString("verdict", rating.Verdict.ToWireName());
        json.WriteStartArray("reasons");
        foreach (var reason in rating.Reasons)
        {
            json.WriteStringValue(reason.ToWireName());
        }

        json.WriteEndArray();
        json.WriteString("words", rating.Words);
        json.WriteBoolean("watched", item.WatchedAt is not null);
        json.WriteStartObject("source");
        json.WriteString("title", item.Title);
        json.WriteString("link", YouTubeVideoId.FromValue(item.VideoId).WatchUrl());
        json.WriteString("maker", item.ChannelName);
        json.WriteString("makerLink", item.ChannelUrl);
        json.WriteString("contentKind", item.ContentKind);
        Write(json, "durationSeconds", item.DurationSeconds);
        json.WriteBoolean("gistDeleted", item.RemovedAt is not null);
        json.WriteEndObject();
        WriteGist(json, gist);
        json.WriteStartArray("suggestions");
        foreach (var suggestion in await taste.ListSuggestionsAsync(item.Id, ct))
        {
            await WriteSuggestionAsync(json, suggestion, suggestion.Id == rating.SuggestionId, ct);
        }

        json.WriteEndArray();
        WriteCaptions(json, item.RemovedAt is null ? null : await items.GetTranscriptAsync(item.Id, ct));
        json.WriteEndObject();
    }

    private static void WriteGist(Utf8JsonWriter json, Gists.Gist gist)
    {
        json.WriteStartObject("gist");
        json.WriteString("language", gist.Language);
        json.WriteString("tldr", gist.Tldr);
        json.WriteString("audience", gist.Audience);
        json.WriteStartArray("keyPoints");
        foreach (var point in gist.KeyPoints)
        {
            json.WriteStartObject();
            json.WriteNumber("startSeconds", point.StartSeconds);
            json.WriteString("text", point.Text);
            json.WriteString("quote", point.Quote);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        if (gist.Additions is null)
        {
            json.WriteNull("additions");
        }
        else
        {
            json.WriteStartArray("additions");
            foreach (var addition in gist.Additions)
            {
                json.WriteStartObject();
                json.WriteNumber("startSeconds", addition.StartSeconds);
                json.WriteString("what", addition.What);
                json.WriteString("kind", addition.Kind.ToWireName());
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        json.WriteStartArray("missing");
        foreach (var range in gist.UncoveredRanges)
        {
            json.WriteStartObject();
            json.WriteNumber("startSeconds", range.StartSeconds);
            json.WriteNumber("endSeconds", range.EndSeconds);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private async Task WriteSuggestionAsync(Utf8JsonWriter json, Suggestion suggestion, bool answered, CancellationToken ct)
    {
        json.WriteStartObject();
        json.WriteBoolean("answeredByRating", answered);
        json.WriteBoolean("ofEarlierGist", suggestion.OfEarlierGist);
        json.WriteString("verdict", suggestion.Verdict.ToWireName());
        json.WriteString("reason", suggestion.Reason);
        json.WriteBoolean("closeCall", suggestion.CloseCall);
        json.WriteStartArray("jumpTo");
        foreach (var mark in suggestion.JumpTo)
        {
            json.WriteStartObject();
            json.WriteString("target", mark.Target == JumpTarget.KeyPoint ? "keyPoint" : "addition");
            json.WriteNumber("ordinal", mark.Ordinal);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteString("provider", suggestion.Provider);
        json.WriteString("model", suggestion.Model);
        json.WriteString("createdAt", suggestion.CreatedAt);
        json.WriteString("tasteDescription", suggestion.TasteHash is null ? null : (await taste.GetTasteTextAsync(suggestion.TasteHash, ct))?.Text);
        json.WriteStartArray("ratingsUsed");
        foreach (var id in suggestion.RatingIds)
        {
            json.WriteStringValue(id);
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteCaptions(Utf8JsonWriter json, Transcript? captions)
    {
        if (captions is null)
        {
            json.WriteNull("captions");
            return;
        }

        json.WriteStartObject("captions");
        json.WriteString("language", captions.Language);
        json.WriteString("kind", captions.Kind == TranscriptKind.Human ? "human" : "auto_generated");
        json.WriteStartArray("segments");
        foreach (var segment in captions.Segments)
        {
            json.WriteStartObject();
            json.WriteNumber("startSeconds", segment.StartSeconds);
            json.WriteNumber("durationSeconds", segment.DurationSeconds);
            json.WriteString("text", segment.Text);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void Write(Utf8JsonWriter json, string name, DateTimeOffset? value)
    {
        if (value is { } known)
        {
            json.WriteString(name, known);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static void Write(Utf8JsonWriter json, string name, int? value)
    {
        if (value is { } known)
        {
            json.WriteNumber(name, known);
        }
        else
        {
            json.WriteNull(name);
        }
    }
}
