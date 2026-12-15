using Microsoft.CommandPalette.Extensions.Toolkit;

namespace GitLabQuickOpen;

internal enum Mode
{
    Service,
    Direct,
}

/// <summary>The settings page of the extension (Command Palette settings, Extensions, GitLab Quick Open).</summary>
internal sealed partial class SettingsManager : JsonSettingsManager
{
    public const string DefaultServiceUrl = "http://127.0.0.1:8765";
    public const string DefaultGitLabUrl = "https://gitlab.com";

    private static readonly string _namespace = "gitlabquickopen";

    private readonly ChoiceSetSetting _mode = new(
        Namespaced(nameof(Mode)),
        "Where projects come from",
        "A gitlab-quickopen service (it holds the token), or GitLab directly with a token stored in Windows Credential Manager",
        [
            new ChoiceSetSetting.Choice("gitlab-quickopen service", "service"),
            new ChoiceSetSetting.Choice("Directly from GitLab", "direct"),
        ]);

    private readonly TextSetting _serviceUrl = new(
        Namespaced(nameof(ServiceUrl)),
        "Service URL",
        "Service mode: http://127.0.0.1:8765, or https://your-host/k/<access key> for a server (the service's home page shows it)",
        DefaultServiceUrl);

    private readonly TextSetting _gitLabUrl = new(
        Namespaced(nameof(GitLabUrl)),
        "GitLab URL",
        "Direct mode: https://gitlab.com or your self-hosted GitLab. Set the token with the \"Set GitLab token\" command.",
        DefaultGitLabUrl);

    private readonly ToggleSetting _membership = new(
        Namespaced(nameof(Membership)),
        "Only projects I am a member of",
        "Direct mode. Off: every project visible to you, internal ones included (not allowed on gitlab.com)",
        true);

    private readonly TextSetting _maxResults = new(
        Namespaced(nameof(MaxResults)),
        "Number of results",
        "How many projects to list",
        "10");

    public SettingsManager()
    {
        FilePath = SettingsJsonPath();
        Settings.Add(_mode);
        Settings.Add(_serviceUrl);
        Settings.Add(_gitLabUrl);
        Settings.Add(_membership);
        Settings.Add(_maxResults);
        LoadSettings();
        Settings.SettingsChanged += (_, _) =>
        {
            SaveSettings();
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public Mode Mode => _mode.Value == "direct" ? Mode.Direct : Mode.Service;

    public string ServiceUrl => string.IsNullOrWhiteSpace(_serviceUrl.Value) ? DefaultServiceUrl : _serviceUrl.Value.Trim();

    public string GitLabUrl => (string.IsNullOrWhiteSpace(_gitLabUrl.Value) ? DefaultGitLabUrl : _gitLabUrl.Value.Trim()).TrimEnd('/');

    public bool Membership => _membership.Value;

    public int MaxResults => int.TryParse(_maxResults.Value, out var n) && n is > 0 and <= 50 ? n : 10;

    /// <summary>Folder of the settings file, also used for the project cache and the open counts.</summary>
    public static string DataDirectory()
    {
        var directory = Utilities.BaseSettingsPath("GitLabQuickOpen");
        Directory.CreateDirectory(directory);
        return directory;
    }

    internal static string SettingsJsonPath() => Path.Combine(DataDirectory(), "settings.json");

    private static string Namespaced(string propertyName) => $"{_namespace}.{propertyName}";
}
