namespace Winnow.Core.Gists;

/// <summary>Advice only; the decision is the user's (FR-012b).</summary>
public enum Verdict
{
    Watch,
    Skim,
    Skip,
}

public enum Completeness
{
    Full,
    Partial,
}
