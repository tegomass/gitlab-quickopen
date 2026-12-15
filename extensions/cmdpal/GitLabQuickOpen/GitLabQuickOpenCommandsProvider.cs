using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GitLabQuickOpen;

public sealed partial class GitLabQuickOpenCommandsProvider : CommandProvider, IDisposable
{
    private readonly SettingsManager _settings = new();
    private readonly Engine _engine;
    private readonly SearchPage _searchPage;
    private readonly ICommandItem[] _commands;

    public GitLabQuickOpenCommandsProvider()
    {
        DisplayName = "GitLab Quick Open";
        Icon = IconHelpers.FromRelativePath("Assets\\StoreLogo.png");
        Settings = _settings.Settings;

        _engine = new Engine(_settings);
        var setTokenPage = new SetTokenPage(_engine);
        _searchPage = new SearchPage(_engine, setTokenPage);
        _commands =
        [
            new CommandItem(_searchPage)
            {
                Title = "GitLab Quick Open",
                Subtitle = "Jump to a GitLab project",
                MoreCommands =
                [
                    new CommandContextItem(_settings.Settings.SettingsPage),
                    new CommandContextItem(setTokenPage),
                    new CommandContextItem(new RemoveTokenCommand(_engine)),
                    new CommandContextItem(new RefreshCommand(_engine)),
                ],
            },
        ];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public new void Dispose()
    {
        _searchPage.Dispose();
        _engine.Dispose();
        base.Dispose();
    }
}
