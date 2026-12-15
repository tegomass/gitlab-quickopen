using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickOpenForGitLab;

internal enum Mode
{
    Service,
    Direct,
}

/// <summary>The settings page of the extension (Command Palette settings, Extensions, Quick Open for GitLab).</summary>
internal sealed partial class SettingsManager : JsonSettingsManager
{
    public const string DefaultServiceUrl = "http://127.0.0.1:8765";
    public const string DefaultGitLabUrl = "https://gitlab.com";

    private static readonly string _namespace = "quickopenforgitlab";

    private readonly ToggleSetting _direct = new(
        Namespaced("Direct"),
        "Read GitLab directly (no quickopen-for-gitlab service)",
        "Off: projects come from a quickopen-for-gitlab service, which holds the token. On: from GitLab, with the token of the \"Set GitLab token\" command, stored in Windows Credential Manager.",
        false);

    private readonly SectionHeading _serviceHeading = new(
        Namespaced("ServiceSection"),
        "quickopen-for-gitlab service",
        "Used when \"Read GitLab directly\" is off.");

    private readonly TextSetting _serviceUrl = new(
        Namespaced(nameof(ServiceUrl)),
        "Service URL",
        "http://127.0.0.1:8765, or https://your-host/k/<access key> for a server (the service's home page shows it)",
        DefaultServiceUrl);

    private readonly SectionHeading _directHeading = new(
        Namespaced("DirectSection"),
        "Directly from GitLab",
        "Used when \"Read GitLab directly\" is on. Set the token with the \"Set GitLab token\" command.");

    private readonly TextSetting _gitLabUrl = new(
        Namespaced(nameof(GitLabUrl)),
        "GitLab URL",
        "https://gitlab.com or your self-hosted GitLab",
        DefaultGitLabUrl);

    private readonly ToggleSetting _membership = new(
        Namespaced(nameof(Membership)),
        "Only projects I am a member of",
        "Off: every project visible to you, internal ones included (not allowed on gitlab.com)",
        true);

    private readonly TextSetting _maxResults = new(
        Namespaced(nameof(MaxResults)),
        "Number of results",
        "How many projects to list",
        "10");

    public SettingsManager()
    {
        FilePath = SettingsJsonPath();
        Settings.Add(_direct);
        Settings.Add(_maxResults);
        Settings.Add(_serviceHeading);
        Settings.Add(_serviceUrl);
        Settings.Add(_directHeading);
        Settings.Add(_gitLabUrl);
        Settings.Add(_membership);
        LoadSettings();
        Settings.SettingsChanged += (_, _) =>
        {
            SaveSettings();
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public Mode Mode => _direct.Value ? Mode.Direct : Mode.Service;

    public string ServiceUrl => string.IsNullOrWhiteSpace(_serviceUrl.Value) ? DefaultServiceUrl : _serviceUrl.Value.Trim();

    public string GitLabUrl => (string.IsNullOrWhiteSpace(_gitLabUrl.Value) ? DefaultGitLabUrl : _gitLabUrl.Value.Trim()).TrimEnd('/');

    public bool Membership => _membership.Value;

    public int MaxResults => int.TryParse(_maxResults.Value, out var n) && n is > 0 and <= 50 ? n : 10;

    /// <summary>Folder of the settings file, also used for the project cache and the open counts.</summary>
    public static string DataDirectory()
    {
        var directory = Utilities.BaseSettingsPath("QuickOpenForGitLab");
        Directory.CreateDirectory(directory);
        return directory;
    }

    internal static string SettingsJsonPath() => Path.Combine(DataDirectory(), "settings.json");

    private static string Namespaced(string propertyName) => $"{_namespace}.{propertyName}";
}
