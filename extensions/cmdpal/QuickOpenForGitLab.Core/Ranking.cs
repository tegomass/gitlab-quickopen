using System.Text.RegularExpressions;

namespace QuickOpenForGitLab.Core;

/// <summary>
/// C# port of the ranking of the Python service (app.py: words_of, prefix_chain,
/// subsequence_score, score_term, usage_bonus, search). Both are tested against
/// tests/ranking_cases.json: change them together.
/// </summary>
public static partial class Ranking
{
    public const int MaxUsageBonus = 49;

    [GeneratedRegex(@"[/_\-.\s]+")]
    private static partial Regex Separators();

    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex CamelBoundary();

    /// <summary>Split on separators and camelCase boundaries, lower-cased.</summary>
    public static string[] WordsOf(string text)
    {
        var words = new List<string>();
        foreach (var part in Separators().Split(text))
        {
            foreach (var w in CamelBoundary().Split(part))
            {
                if (w.Length > 0)
                {
                    words.Add(w.ToLowerInvariant());
                }
            }
        }

        return [.. words];
    }

    /// <summary>
    /// True if term is a concatenation of prefixes of words taken in order (words may be skipped):
    /// "pgs" and "paygatser" both match [payment, gateway, service, ...].
    /// </summary>
    public static bool PrefixChain(string term, string[] words)
    {
        var memo = new Dictionary<(int, int), bool>();

        bool Rec(int ti, int wi)
        {
            if (ti == term.Length)
            {
                return true;
            }

            if (memo.TryGetValue((ti, wi), out var cached))
            {
                return cached;
            }

            var result = false;
            for (var k = wi; k < words.Length && !result; k++)
            {
                var w = words[k];
                for (var n = Math.Min(w.Length, term.Length - ti); n > 0; n--)
                {
                    if (string.CompareOrdinal(w, 0, term, ti, n) == 0 && Rec(ti + n, k + 1))
                    {
                        result = true;
                        break;
                    }
                }
            }

            memo[(ti, wi)] = result;
            return result;
        }

        return Rec(0, 0);
    }

    /// <summary>0 if term is not a subsequence of text, else 1..99 (more adjacent letters, higher).</summary>
    public static int SubsequenceScore(string term, string text)
    {
        int pos = 0, adjacent = 0, last = -2;
        foreach (var ch in term)
        {
            pos = text.IndexOf(ch, pos);
            if (pos < 0)
            {
                return 0;
            }

            if (pos == last + 1)
            {
                adjacent++;
            }

            last = pos;
            pos++;
        }

        return 1 + (int)(98.0 * adjacent / Math.Max(1, term.Length - 1));
    }

    /// <summary>Relevance of one lower-case query term for a project; 0 means no match.</summary>
    public static int ScoreTerm(string term, ProjectEntry p)
    {
        if (p.NameLower == term || p.PathLower == term)
        {
            return 1000;
        }

        if (p.NameLower.StartsWith(term, StringComparison.Ordinal) ||
            p.NameAcronym.StartsWith(term, StringComparison.Ordinal))
        {
            return 800;
        }

        if (PrefixChain(term, p.NameWords))
        {
            return 650;
        }

        if (p.NameWords.Any(w => w.StartsWith(term, StringComparison.Ordinal)))
        {
            return 600;
        }

        if (PrefixChain(term, p.PathWords))
        {
            return 450;
        }

        if (p.NameLower.Contains(term, StringComparison.Ordinal))
        {
            return 350;
        }

        if (p.PathLower.Contains(term, StringComparison.Ordinal))
        {
            return 250;
        }

        var sub = SubsequenceScore(term, p.PathLower);
        return sub > 0 ? 100 + sub : 0;
    }

    /// <summary>0..49 for the projects opened most: reorders within a relevance tier, never across.</summary>
    public static int UsageBonus(int count) =>
        count > 0 ? Math.Min(MaxUsageBonus, (int)(15 * Math.Log2(1 + count))) : 0;

    /// <summary>
    /// Projects matching every whitespace-separated term, by relevance (plus the usage bonus), then
    /// most recent activity, then path. <paramref name="usage"/> is keyed by lower-case path.
    /// </summary>
    public static IReadOnlyList<ScoredProject> Search(
        IReadOnlyList<ProjectEntry> projects,
        string query,
        int limit,
        IReadOnlyDictionary<string, int>? usage = null)
    {
        var terms = query.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length == 0)
        {
            return [];
        }

        var scored = new List<ScoredProject>();
        foreach (var p in projects)
        {
            var total = 0;
            foreach (var t in terms)
            {
                var s = ScoreTerm(t, p);
                if (s == 0)
                {
                    total = 0;
                    break;
                }

                total += s;
            }

            if (total > 0)
            {
                var count = usage is not null && usage.TryGetValue(p.PathLower, out var c) ? c : 0;
                scored.Add(new ScoredProject(total + UsageBonus(count), p));
            }
        }

        return [.. scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Project.LastActivityAt, StringComparer.Ordinal)
            .ThenBy(x => x.Project.PathLower, StringComparer.Ordinal)
            .Take(limit)];
    }
}
