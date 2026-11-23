namespace Winnow.Core.Abstractions;

/// <summary>
/// Wakes idle workers when work arrives, so nothing polls on a timer (research R6). Every
/// <see cref="Raise"/> wakes all waiters; a waiter that read <see cref="Version"/> before checking the
/// queue cannot miss a signal raised in between.
/// </summary>
public interface IProcessingSignal
{
    long Version { get; }

    void Raise();

    /// <summary>Completes when the version differs from <paramref name="sinceVersion"/>, or the timeout passes.</summary>
    Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken);
}
