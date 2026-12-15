using System.Text.Json;

namespace QuickOpenForGitLab.Core;

/// <summary>
/// Direct mode: the project list in memory, saved to disk so it is usable at once after a restart,
/// refreshed from GitLab when older than the refresh interval or when the settings change.
/// </summary>
public sealed class ProjectCache : IDisposable
{
    private readonly GitLabClient client;
    private readonly string filePath;
    private readonly TimeSpan refreshInterval;
    private readonly SemaphoreSlim _refreshing = new(1, 1);
    private CacheFileDto? _file;
    private IReadOnlyList<ProjectEntry> _projects;

    public ProjectCache(GitLabClient client, string filePath, TimeSpan refreshInterval)
    {
        this.client = client;
        this.filePath = filePath;
        this.refreshInterval = refreshInterval;
        _file = Load(filePath);
        _projects = ToEntries(_file);
    }

    public void Dispose() => _refreshing.Dispose();

    public IReadOnlyList<ProjectEntry> Projects => _projects;

    public DateTimeOffset? RefreshedAt => _file?.RefreshedAt;

    public string? TokenExpiresAt => _file?.TokenExpiresAt;

    public string? LastError { get; private set; }

    public bool TokenRejected { get; private set; }

    public bool IsRefreshing => _refreshing.CurrentCount == 0;

    /// <summary>True when the cached list was made for other settings, or is too old.</summary>
    public bool IsStale(string gitLabUrl, bool membership, DateTimeOffset now) =>
        _file is null || _file.GitLabUrl != gitLabUrl || _file.Membership != membership ||
        now - _file.RefreshedAt > refreshInterval;

    /// <summary>Use the cache only for the settings it was made with.</summary>
    public bool Matches(string gitLabUrl, bool membership) =>
        _file is not null && _file.GitLabUrl == gitLabUrl && _file.Membership == membership;

    /// <summary>Fetch the list from GitLab; one refresh at a time. Returns false on failure (see LastError).</summary>
    public async Task<bool> RefreshAsync(string gitLabUrl, string token, bool membership, CancellationToken ct)
    {
        if (!await _refreshing.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return false; // already running
        }

        try
        {
            var expiry = await client.FetchTokenExpiryAsync(gitLabUrl, token, ct).ConfigureAwait(false);
            var projects = await client.FetchProjectsAsync(gitLabUrl, token, membership, ct).ConfigureAwait(false);
            var file = new CacheFileDto(gitLabUrl, membership, DateTimeOffset.UtcNow, expiry,
                [.. projects.Select(p => new CachedProjectDto(p.Path, p.Name, p.WebUrl, p.LastActivityAt))]);
            AtomicFile.Write(filePath, JsonSerializer.Serialize(file, CoreJson.Default.CacheFileDto));
            _file = file;
            _projects = projects;
            LastError = null;
            TokenRejected = false;
            return true;
        }
        catch (TokenRejectedException e)
        {
            TokenRejected = true;
            LastError = e.Message;
            return false;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException)
        {
            LastError = e.Message;
            return false;
        }
        finally
        {
            _refreshing.Release();
        }
    }

    private static CacheFileDto? Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CoreJson.Default.CacheFileDto);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<ProjectEntry> ToEntries(CacheFileDto? file) =>
        file?.Projects.Select(p => new ProjectEntry(p.Path, p.Name, p.WebUrl, p.LastActivityAt)).ToList() ?? [];
}
