using System.Collections.Concurrent;
using Winnow.Core.Abstractions;

namespace Winnow.Infrastructure.Processing;

/// <summary>One cancellation per item being processed, so that deleting the item can stop its worker.</summary>
public sealed class ProcessingCancellationRegistry : IProcessingCancellation
{
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new();

    /// <summary>Makes <paramref name="processing"/> cancellable by item ID until the returned handle is disposed.</summary>
    public IDisposable Track(string itemId, CancellationTokenSource processing)
    {
        _running[itemId] = processing;
        return new Registration(this, itemId, processing);
    }

    public void Cancel(string itemId)
    {
        if (_running.TryGetValue(itemId, out var processing))
        {
            try
            {
                processing.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The work finished a moment ago.
            }
        }
    }

    private sealed class Registration(ProcessingCancellationRegistry owner, string itemId, CancellationTokenSource processing) : IDisposable
    {
        public void Dispose() => owner._running.TryRemove(new KeyValuePair<string, CancellationTokenSource>(itemId, processing));
    }
}
