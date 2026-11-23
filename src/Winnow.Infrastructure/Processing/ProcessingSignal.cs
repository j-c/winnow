using Winnow.Core.Abstractions;

namespace Winnow.Infrastructure.Processing;

/// <summary>Wakes idle workers when work arrives, so nothing polls on a timer (research R6).</summary>
public sealed class ProcessingSignal(TimeProvider time) : IProcessingSignal
{
    private readonly Lock _gate = new();
    private long _version;
    private TaskCompletionSource _raised = NewSource();

    public long Version
    {
        get
        {
            lock (_gate)
            {
                return _version;
            }
        }
    }

    public void Raise()
    {
        TaskCompletionSource previous;
        lock (_gate)
        {
            _version++;
            previous = _raised;
            _raised = NewSource();
        }

        previous.TrySetResult();
    }

    public async Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        Task waiting;
        lock (_gate)
        {
            if (_version != sinceVersion)
            {
                return;
            }

            waiting = _raised.Task;
        }

        try
        {
            await waiting.WaitAsync(timeout ?? Timeout.InfiniteTimeSpan, time, cancellationToken);
        }
        catch (TimeoutException)
        {
            // The wait simply ended: the caller looks at the queue again.
        }
    }

    private static TaskCompletionSource NewSource() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
