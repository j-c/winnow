using System.Text.Json.Serialization;

namespace Winnow.Core.Gists;

/// <summary>What a part of the source that the gist does not carry is worth (003 FR-010).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AdditionKind>))]
public enum AdditionKind
{
    /// <summary>It teaches something that the gist does not state.</summary>
    Substance,

    /// <summary>It adds no new point: introductions, repetition, asides, promotion, small talk.</summary>
    Filler,
}

/// <summary>One part of what watching adds beyond the gist: a fact about the source, independent of anybody's taste.</summary>
public sealed record Addition(int StartSeconds, string What, AdditionKind Kind)
{
    public const int MaxCount = 12;

    /// <summary>Descriptions are under 200 characters (003 FR-010).</summary>
    public const int MaxTextLength = 199;
}
