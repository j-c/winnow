namespace Winnow.Core.Items;

/// <summary>Whether a finished item has the suggestion it should have (specs/003-owner-taste/data-model.md).</summary>
public enum SuggestionState
{
    /// <summary>Nothing to do: the latest attempt gave a suggestion.</summary>
    Ready,

    /// <summary>The owner asked for a new one, and a worker makes or will make it.</summary>
    Pending,

    /// <summary>The latest attempt gave none. An earlier suggestion, if there is one, stays the current one.</summary>
    Failed,
}
