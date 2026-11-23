namespace Winnow.Core.Items;

/// <summary>Where an item is in its life (FR-006).</summary>
public enum ItemStatus
{
    Queued,
    FetchingCaptions,
    Summarising,
    Done,
    Failed,
}
