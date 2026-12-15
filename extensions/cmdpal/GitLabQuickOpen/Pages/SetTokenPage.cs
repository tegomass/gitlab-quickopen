using System.Text.Json.Nodes;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GitLabQuickOpen;

/// <summary>Masked token input (Adaptive Card); the token goes to Windows Credential Manager only.</summary>
internal sealed partial class SetTokenPage : ContentPage
{
    private readonly SetTokenForm _form;

    public SetTokenPage(Engine engine)
    {
        _form = new SetTokenForm(engine);
        Name = "Set GitLab token";
        Title = "Set GitLab token";
        Icon = new IconInfo("\uE8D7"); // Permissions
    }

    public override IContent[] GetContent()
    {
        _form.Refresh();
        return [_form];
    }
}

internal sealed partial class SetTokenForm : FormContent
{
    private readonly Engine _engine;

    public SetTokenForm(Engine engine)
    {
        _engine = engine;
        TemplateJson = """
        {
          "type": "AdaptiveCard",
          "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
          "version": "1.5",
          "body": [
            { "type": "TextBlock", "text": "GitLab token for ${gitlab}", "weight": "Bolder", "size": "Medium", "wrap": true },
            { "type": "TextBlock", "wrap": true,
              "text": "Create a personal access token with the read_api scope only (GitLab, Preferences, Access tokens). It is stored in Windows Credential Manager, never in a file. ${status}" },
            { "type": "Input.Text", "id": "token", "style": "Password", "placeholder": "glpat-...",
              "isRequired": true, "errorMessage": "Paste the token" }
          ],
          "actions": [ { "type": "Action.Submit", "title": "Save token" } ]
        }
        """;
        Refresh();
    }

    public void Refresh()
    {
        var url = _engine.Settings.GitLabUrl;
        var status = TokenStore.Get(url) is null ? "No token saved yet." : "A token is saved; saving replaces it.";
        DataJson = new JsonObject { ["gitlab"] = url, ["status"] = status }.ToJsonString();
    }

    public override CommandResult SubmitForm(string payload)
    {
        var token = JsonNode.Parse(payload)?["token"]?.GetValue<string>()?.Trim();
        if (string.IsNullOrEmpty(token))
        {
            return CommandResult.KeepOpen();
        }

        TokenStore.Set(_engine.Settings.GitLabUrl, token);
        _engine.RefreshNow();
        return CommandResult.ShowToast(_engine.Settings.Mode == Mode.Direct
            ? "Token saved. Loading your GitLab projects..."
            : "Token saved. Switch \"Where projects come from\" to \"Directly from GitLab\" in the settings to use it.");
    }
}
