using System.Net;
using System.Net.Http.Json;

namespace QuickOpenForGitLab.Core;

/// <summary>Service mode: asks a quickopen-for-gitlab service (local or on a server) for matches.</summary>
public sealed class ServiceClient(HttpClient http)
{
    /// <summary>
    /// The base URL as the user pasted it: http://127.0.0.1:8765, https://host/k/&lt;key&gt;,
    /// with or without a trailing slash or a trailing page path.
    /// </summary>
    public static string NormalizeBase(string url)
    {
        var u = url.Trim();
        foreach (var suffix in new[] { "/suggest", "/projects", "/go", "/health", "/opensearch.xml" })
        {
            var i = u.IndexOf(suffix, StringComparison.OrdinalIgnoreCase);
            if (i > 0 && (i + suffix.Length == u.Length || u[i + suffix.Length] is '?' or '/'))
            {
                u = u[..i];
            }
        }

        return u.TrimEnd('/');
    }

    public static string GoUrl(string baseUrl, string query) =>
        NormalizeBase(baseUrl) + "/go?q=" + Uri.EscapeDataString(query);

    public async Task<(IReadOnlyList<ProjectEntry> Projects, string? Warning)> SearchAsync(
        string baseUrl, string query, CancellationToken ct)
    {
        var url = NormalizeBase(baseUrl) + "/projects?q=" + Uri.EscapeDataString(query);
        using var response = await http.GetAsync(url, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new HttpRequestException(
                "the service has no /projects endpoint: check the URL (and the access key), " +
                "or update quickopen-for-gitlab to 1.2 or later", null, HttpStatusCode.NotFound);
        }

        response.EnsureSuccessStatusCode();
        var dto = await response.Content.ReadFromJsonAsync(CoreJson.Default.ServiceResponseDto, ct).ConfigureAwait(false);
        var projects = dto?.Projects.Select(p => new ProjectEntry(p.Path, p.Name, p.WebUrl, null)).ToList() ?? [];
        return (projects, dto?.Warning);
    }
}
