using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Winnow.Infrastructure.Persistence;

/// <summary>Stores a list as JSON text (TEXT on SQLite, jsonb on PostgreSQL).</summary>
internal static class JsonColumn
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static ValueConverter<IReadOnlyList<T>, string> Converter<T>() =>
        new(
            list => JsonSerializer.Serialize(list, Options),
            json => (IReadOnlyList<T>)(JsonSerializer.Deserialize<List<T>>(json, Options) ?? new List<T>()));

    public static ValueComparer<IReadOnlyList<T>> Comparer<T>() =>
        new(
            (a, b) => ReferenceEquals(a, b) || (a != null && b != null && a.SequenceEqual(b)),
            list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
            list => list.ToList());
}
