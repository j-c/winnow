namespace Winnow.Core.Abstractions;

/// <summary>Creates identifiers that sort by creation time (ULIDs), so "newest first" needs no extra column.</summary>
public interface IIdGenerator
{
    string NewId();
}
