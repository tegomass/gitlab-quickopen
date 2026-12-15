using QuickOpenForGitLab.Core;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickOpenForGitLab;

/// <summary>The list that updates as you type.</summary>
internal sealed partial class SearchPage : DynamicListPage, IDisposable
{
    private static readonly IconInfo ProjectIcon = new("\uE8B7"); // Folder
    private static readonly IconInfo WarningIcon = new("\uE7BA"); // Warning

    private readonly Engine _engine;
    private readonly SetTokenPage _setTokenPage;
    private readonly Lock _lock = new();
    private CancellationTokenSource? _pending;
    private IListItem[] _items = [];

    public SearchPage(Engine engine, SetTokenPage setTokenPage)
    {
        _engine = engine;
        _setTokenPage = setTokenPage;
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
        Title = "Quick Open for GitLab";
        Name = "Search";
        PlaceholderText = "Search your GitLab projects: acronyms (pgs), word starts (graph man), letters in order";
        _engine.ProjectsChanged += (_, _) => Search(SearchText);
        _engine.Settings.Changed += (_, _) => Search(SearchText);
        Search(string.Empty);
    }

    public override void UpdateSearchText(string oldSearch, string newSearch) => Search(newSearch);

    public override IListItem[] GetItems() => _items;

    public void Dispose()
    {
        lock (_lock)
        {
            _pending?.Cancel();
            _pending?.Dispose();
        }
    }

    private void Search(string query)
    {
        CancellationTokenSource cts;
        lock (_lock)
        {
            _pending?.Cancel();
            _pending?.Dispose();
            _pending = cts = new CancellationTokenSource();
        }

        IsLoading = true;
        _ = Task.Run(async () =>
        {
            try
            {
                var outcome = await _engine.SearchAsync(query, cts.Token).ConfigureAwait(false);
                if (!cts.IsCancellationRequested)
                {
                    _items = Build(outcome);
                    IsLoading = outcome.Status == SearchStatus.Loading;
                    RaiseItemsChanged(_items.Length);
                }
            }
            catch (OperationCanceledException)
            {
                // a newer query replaced this one
            }
        });
    }

    private IListItem[] Build(SearchOutcome outcome)
    {
        var items = new List<IListItem>();
        if (outcome.Warning is { } warning)
        {
            items.Add(new ListItem(new OpenUrlInBrowserCommand(_engine.WarningUrl(warning), "Open GitLab access tokens"))
            {
                Title = warning.Replace(Warnings.Prefix, string.Empty, StringComparison.Ordinal),
                Icon = WarningIcon,
            });
        }

        switch (outcome.Status)
        {
            case SearchStatus.NeedsToken:
                items.Add(new ListItem(_setTokenPage)
                {
                    Title = "Set your GitLab token",
                    Subtitle = $"Direct mode reads {_engine.Settings.GitLabUrl} with a read_api personal access token",
                    Icon = WarningIcon,
                });
                items.Add(SettingsItem("Or use a quickopen-for-gitlab service instead"));
                break;
            case SearchStatus.Loading:
                items.Add(new ListItem(new NoOpCommand())
                {
                    Title = "Loading your projects from GitLab...",
                    Subtitle = "A few seconds per hundred projects, once; then they are cached",
                });
                break;
            case SearchStatus.Error:
                items.Add(new ListItem(new NoOpCommand()) { Title = "Something went wrong", Subtitle = outcome.Message ?? "", Icon = WarningIcon });
                items.Add(SettingsItem("Check the settings"));
                break;
            case SearchStatus.BlankQuery:
                items.Add(new ListItem(new NoOpCommand())
                {
                    Title = outcome.Projects.Count > 0
                        ? $"Type to search {outcome.Projects.Count} GitLab projects"
                        : "Type to search your GitLab projects",
                    Subtitle = "pgs finds Payment_Gateway_Service, graph man finds graphics-management",
                });
                break;
            default:
                if (outcome.Projects.Count == 0)
                {
                    items.Add(new ListItem(new NoOpCommand()) { Title = "No matching project" });
                }

                items.AddRange(outcome.Projects.Select(ProjectItem));
                break;
        }

        return [.. items];
    }

    private ListItem ProjectItem(ProjectEntry p) => new(new OpenProjectCommand(_engine, p))
    {
        Title = p.Name,
        Subtitle = p.Path,
        Icon = ProjectIcon,
        MoreCommands = [new CommandContextItem(new CopyTextCommand(p.WebUrl) { Name = "Copy project URL" })],
    };

    private ListItem SettingsItem(string title) => new(_engine.Settings.Settings.SettingsPage)
    {
        Title = title,
        Subtitle = "Command Palette settings, Extensions, Quick Open for GitLab",
        Icon = new IconInfo("\uE713"), // Settings
    };
}
