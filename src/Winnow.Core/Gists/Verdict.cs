namespace Winnow.Core.Gists;

/// <summary>Advice only; the decision is the user's (FR-012b). Which one fits is a matter of taste, so it is not part of the gist (003 FR-013).</summary>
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
