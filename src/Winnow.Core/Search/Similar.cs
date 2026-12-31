using System.Text;

namespace Winnow.Core.Search;

/// <summary>
/// The words that somebody may have meant who mistyped one (matching.md, 4). Counted are the least steps from one word to the other: a letter
/// too few, too many or wrong, or two neighbours swapped.
/// </summary>
/// <remarks>Used by one search and not by several at once: it keeps its rows for the next word.</remarks>
public sealed class Similar
{
    private readonly string _typed;
    private readonly int _steps;
    private readonly bool _withBeginnings;
    private int[] _before;
    private int[] _last;
    private int[] _now;

    private Similar(string typed, int steps, bool withBeginnings)
    {
        (_typed, _steps, _withBeginnings) = (typed, steps, withBeginnings);
        (_before, _last, _now) = (new int[typed.Length + steps + 1], new int[typed.Length + steps + 1], new int[typed.Length + steps + 1]);
    }

    /// <summary>Null for a word that has no similar ones: a short one, a name like "C++" or "H2O", and one of a writing without spaces.</summary>
    /// <param name="typed">Prepared, and without the marks between its parts.</param>
    public static Similar? To(string typed)
    {
        var letters = typed.EnumerateRunes().Count();
        return letters < 4 || Folding.HasNoSpaces(typed) || typed.EnumerateRunes().Any(r => r.Value is '+' or '#' || Rune.IsDigit(r))
            ? null
            : new Similar(typed, letters < 8 ? 1 : 2, letters > 4); // the beginnings of four letters would find too much (research.md, R4)
    }

    /// <summary>Also true for the word itself. Whether something fits exactly is looked at first.</summary>
    public bool Fits(string word)
    {
        if (_typed.Length - word.Length > _steps || (!_withBeginnings && word.Length - _typed.Length > _steps))
        {
            return false;
        }

        var length = Math.Min(word.Length, _typed.Length + _steps);
        for (var at = 0; at <= length; at++)
        {
            _last[at] = at;
        }

        var leastBefore = 0;
        for (var i = 1; i <= _typed.Length; i++)
        {
            (_before, _last, _now) = i == 1 ? (_before, _last, _now) : (_last, _now, _before);
            var least = _now[0] = i;
            for (var j = 1; j <= length; j++)
            {
                var steps = Math.Min(Math.Min(_last[j], _now[j - 1]) + 1, _last[j - 1] + (_typed[i - 1] == word[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && _typed[i - 1] == word[j - 2] && _typed[i - 2] == word[j - 1])
                {
                    steps = Math.Min(steps, _before[j - 2] + 1);
                }

                _now[j] = steps;
                least = Math.Min(least, steps);
            }

            if (least > _steps && leastBefore > _steps)
            {
                return false; // swapped neighbours look two rows back, so one row alone says nothing
            }

            leastBefore = least;
        }

        return _withBeginnings ? _now.AsSpan(0, length + 1).ContainsAnyInRange(0, _steps) : _now[length] <= _steps;
    }
}
