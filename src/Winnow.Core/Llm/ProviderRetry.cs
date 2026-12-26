using Microsoft.Extensions.Logging;

namespace Winnow.Core.Llm;

/// <summary>
/// Trying again within a step that must not take long, such as the verdict and the tags: a temporary provider error is tried again after a
/// short wait, any other error is final. (A whole item that fails waits longer: <c>RetryPolicy</c>.)
/// </summary>
/// <param name="delays">How long to wait before each further try.</param>
public sealed class ProviderRetry(IReadOnlyList<TimeSpan> delays, TimeProvider time, ILogger logger)
{
    public static IReadOnlyList<TimeSpan> DefaultDelays { get; } = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8)];

    /// <returns>The first answer without an error, or the last one with the error that ended it.</returns>
    public async Task<T> RunAsync<T>(string itemId, string task, Func<Task<T>> call, Func<T, LlmError?> error, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var result = await call();
            if (error(result) is not { } problem)
            {
                return result;
            }

            if (problem.Kind != LlmErrorKind.Unavailable || attempt >= delays.Count)
            {
                logger.LogWarning("Task {Task} for item {ItemId} failed: {Kind}", task, itemId, problem.Kind);
                return result;
            }

            await Task.Delay(delays[attempt], time, cancellationToken);
        }
    }
}
