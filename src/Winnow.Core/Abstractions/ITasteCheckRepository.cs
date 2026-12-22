using Winnow.Core.Taste;

namespace Winnow.Core.Abstractions;

/// <summary>Stores checks of the owner's taste (003 FR-033): the latest finished one, and beside it the one that is running or was not finished.</summary>
public interface ITasteCheckRepository
{
    /// <summary>Stores a check that starts now, in place of one that was not finished.</summary>
    Task AddAsync(TasteCheck check, CancellationToken cancellationToken);

    /// <summary>All stored checks, newest first.</summary>
    Task<IReadOnlyList<TasteCheck>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The results of a check, of the newest rating first.</summary>
    Task<IReadOnlyList<CheckResult>> GetResultsAsync(string checkId, CancellationToken cancellationToken);

    /// <summary>Counts one more gist as done, with its result unless its rating was removed meanwhile. Returns false when the check itself is gone.</summary>
    Task<bool> AddResultAsync(string checkId, CheckResult? result, CancellationToken cancellationToken);

    /// <summary>Ends a check with the tokens of all its calls. A finished one replaces every other.</summary>
    Task EndAsync(string checkId, TasteCheckState state, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>At startup: a check that a previous run left behind is no longer running.</summary>
    Task InterruptRunningAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
