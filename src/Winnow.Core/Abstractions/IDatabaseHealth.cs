namespace Winnow.Core.Abstractions;

public interface IDatabaseHealth
{
    /// <summary>True if the database can be reached right now. Never throws.</summary>
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken);
}
