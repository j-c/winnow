namespace Winnow.Core.Abstractions;

/// <summary>Lets deleting an item stop the work in progress on it (FR-023).</summary>
public interface IProcessingCancellation
{
    /// <summary>Cancels the processing of this item if a worker is running it; does nothing otherwise.</summary>
    void Cancel(string itemId);
}
