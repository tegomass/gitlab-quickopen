using System.Diagnostics;
using QuickOpenForGitLab.Core;

namespace QuickOpenForGitLab;

internal enum SearchStatus
{
    Ok,
    BlankQuery,
    NeedsToken,
    Loading,
    Error,
}

internal sealed record SearchOutcome(
    SearchStatus Status,
    IReadOnlyList<ProjectEntry> Projects,
    string? Warning = null,
    string? Message = null);

/// <summary>Searches in the chosen mode, opens projects, keeps the direct-mode cache fresh.</summary>
internal sealed partial class Engine : IDisposable
{
    public const string TokenPage = "/-/user_settings/personal_access_tokens";

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(1);

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly ServiceClient _service;
    private readonly ProjectCache _cache;
    private readonly UsageStore _usage;

    public Engine(SettingsManager settings)
    {
        Settings = settings;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("quickopen-for-gitlab-cmdpal/1.2");
        _service = new ServiceClient(_http);
        var dir = SettingsManager.DataDirectory();
        _cache = new ProjectCache(new GitLabClient(_http), Path.Combine(dir, "projects.json"), RefreshInterval);
        _usage = new UsageStore(Path.Combine(dir, "usage.json"));
        Settings.Changed += (_, _) => EnsureFresh();
    }

    /// <summary>Raised when a background refresh of the project list ends.</summary>
    public event EventHandler? ProjectsChanged;

    public SettingsManager Settings { get; }

    public async Task<SearchOutcome> SearchAsync(string query, CancellationToken ct)
    {
        if (Settings.Mode == Mode.Service)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return new SearchOutcome(SearchStatus.BlankQuery, []);
            }

            try
            {
                var (projects, warning) = await _service.SearchAsync(Settings.ServiceUrl, query, ct).ConfigureAwait(false);
                return new SearchOutcome(SearchStatus.Ok, projects.Take(Settings.MaxResults).ToList(), warning);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                if (ct.IsCancellationRequested)
                {
                    throw;
                }

                return new SearchOutcome(SearchStatus.Error, [],
                    Message: $"Can't reach quickopen-for-gitlab at {ServiceClient.NormalizeBase(Settings.ServiceUrl)}: {e.Message}");
            }
        }

        if (TokenStore.Get(Settings.GitLabUrl) is null)
        {
            return new SearchOutcome(SearchStatus.NeedsToken, []);
        }

        EnsureFresh();
        var cached = _cache.Matches(Settings.GitLabUrl, Settings.Membership) ? _cache.Projects : [];
        var warningText = Warnings.For(_cache.TokenRejected, _cache.TokenExpiresAt, DateOnly.FromDateTime(DateTime.Today));
        if (cached.Count == 0)
        {
            return _cache.LastError is { } error && !_cache.IsRefreshing
                ? new SearchOutcome(SearchStatus.Error, [], warningText, $"Can't load projects from {Settings.GitLabUrl}: {error}")
                : new SearchOutcome(SearchStatus.Loading, []);
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return new SearchOutcome(SearchStatus.BlankQuery, cached, warningText);
        }

        var results = Ranking.Search(cached, query, Settings.MaxResults, _usage.Counts);
        return new SearchOutcome(SearchStatus.Ok, results.Select(r => r.Project).ToList(), warningText);
    }

    /// <summary>Open a project in the browser; it counts as an open for the ranking.</summary>
    public void Open(ProjectEntry project)
    {
        if (Settings.Mode == Mode.Service)
        {
            Launch(ServiceClient.GoUrl(Settings.ServiceUrl, project.Path)); // the service counts it
        }
        else
        {
            _usage.Record(project.Path);
            Launch(project.WebUrl);
        }
    }

    /// <summary>Where a warning leads: the GitLab token page.</summary>
    public string WarningUrl(string warning) => Settings.Mode == Mode.Service
        ? ServiceClient.GoUrl(Settings.ServiceUrl, warning) // the service redirects warnings to the token page
        : Settings.GitLabUrl + TokenPage;

    /// <summary>Direct mode: refresh now, in the background.</summary>
    public void RefreshNow() => StartRefresh();

    public void Dispose()
    {
        _cache.Dispose();
        _http.Dispose();
    }

    internal static void Launch(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    private void EnsureFresh()
    {
        if (Settings.Mode == Mode.Direct && _cache.IsStale(Settings.GitLabUrl, Settings.Membership, DateTimeOffset.UtcNow))
        {
            StartRefresh();
        }
    }

    private void StartRefresh()
    {
        if (Settings.Mode != Mode.Direct || _cache.IsRefreshing || TokenStore.Get(Settings.GitLabUrl) is not { } token)
        {
            return;
        }

        var (url, membership) = (Settings.GitLabUrl, Settings.Membership);
        _ = Task.Run(async () =>
        {
            await _cache.RefreshAsync(url, token, membership, CancellationToken.None).ConfigureAwait(false);
            ProjectsChanged?.Invoke(this, EventArgs.Empty);
        });
    }
}
