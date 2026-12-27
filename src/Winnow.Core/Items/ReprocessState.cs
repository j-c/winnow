namespace Winnow.Core.Items;

/// <summary>Whether a finished item's gist is being made again (specs/005-gist-tags/data-model.md).</summary>
public enum ReprocessState
{
    /// <summary>Nothing to do: it was never asked for, or the new gist is there.</summary>
    None,

    /// <summary>The owner asked for it, and a worker makes or will make it. The old gist stays until then.</summary>
    Pending,

    /// <summary>The latest attempt gave no new gist, and the old one is as it was.</summary>
    Failed,
}
