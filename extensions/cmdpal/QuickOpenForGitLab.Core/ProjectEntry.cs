namespace QuickOpenForGitLab.Core;

/// <summary>A GitLab project, with the lower-cased forms the ranking compares.</summary>
public sealed class ProjectEntry
{
    public ProjectEntry(string path, string name, string webUrl, string? lastActivityAt)
    {
        Path = path;
        Name = name;
        WebUrl = webUrl;
        LastActivityAt = lastActivityAt ?? string.Empty;
        PathLower = path.ToLowerInvariant();
        NameLower = name.ToLowerInvariant();
        NameWords = Ranking.WordsOf(name);
        PathWords = Ranking.WordsOf(path);
        NameAcronym = string.Concat(NameWords.Select(w => w[0]));
    }

    public string Path { get; }

    public string Name { get; }

    public string WebUrl { get; }

    /// <summary>ISO 8601 timestamp, or empty; compared as a string, like the Python service.</summary>
    public string LastActivityAt { get; }

    internal string PathLower { get; }

    internal string NameLower { get; }

    internal string[] NameWords { get; }

    internal string[] PathWords { get; }

    internal string NameAcronym { get; }
}

/// <summary>One search result.</summary>
public readonly record struct ScoredProject(int Score, ProjectEntry Project);
