using QuickOpenForGitLab.Core;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickOpenForGitLab;

internal sealed partial class OpenProjectCommand(Engine engine, ProjectEntry project) : InvokableCommand
{
    public override string Name => "Open in browser";

    public override IconInfo Icon => new("\uE8A7"); // OpenInNewWindow

    public override CommandResult Invoke()
    {
        engine.Open(project);
        return CommandResult.Dismiss();
    }
}

internal sealed partial class OpenUrlInBrowserCommand(string url, string name) : InvokableCommand
{
    public override string Name => name;

    public override CommandResult Invoke()
    {
        Engine.Launch(url);
        return CommandResult.Dismiss();
    }
}

internal sealed partial class RemoveTokenCommand(Engine engine) : InvokableCommand
{
    public override string Name => "Remove GitLab token";

    public override IconInfo Icon => new("\uE74D"); // Delete

    public override CommandResult Invoke() => TokenStore.Remove(engine.Settings.GitLabUrl)
        ? CommandResult.ShowToast($"Token for {engine.Settings.GitLabUrl} removed from Windows Credential Manager")
        : CommandResult.ShowToast($"No token saved for {engine.Settings.GitLabUrl}");
}

internal sealed partial class RefreshCommand(Engine engine) : InvokableCommand
{
    public override string Name => "Refresh project list";

    public override IconInfo Icon => new("\uE72C"); // Refresh

    public override CommandResult Invoke()
    {
        if (engine.Settings.Mode == Mode.Service)
        {
            return CommandResult.ShowToast("In service mode, the quickopen-for-gitlab service refreshes the list itself (hourly)");
        }

        engine.RefreshNow();
        return CommandResult.ShowToast("Refreshing your GitLab projects");
    }
}
