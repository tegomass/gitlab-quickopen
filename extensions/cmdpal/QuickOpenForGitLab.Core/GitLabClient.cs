using System.Net;
using System.Net.Http.Json;

namespace QuickOpenForGitLab.Core;

/// <summary>Thrown when GitLab refuses the token (HTTP 401).</summary>
public sealed class TokenRejectedException() : Exception("GitLab refused the token (HTTP 401)");

/// <summary>Direct mode: reads the project list from the GitLab API with a read_api token.</summary>
public sealed class GitLabClient(HttpClient http)
{
    public static string ApiBase(string gitLabUrl) => gitLabUrl.TrimEnd('/') + "/api/v4/";

    public async Task<List<ProjectEntry>> FetchProjectsAsync(
        string gitLabUrl, string token, bool membership, CancellationToken ct)
    {
        var projects = new List<ProjectEntry>();
        var page = "1";
        while (!string.IsNullOrEmpty(page))
        {
            var url = ApiBase(gitLabUrl) + $"projects?membership={(membership ? "true" : "false")}" +
                      $"&simple=true&per_page=100&order_by=id&sort=asc&page={page}";
            using var response = await SendAsync(url, token, ct).ConfigureAwait(false);
            var batch = await response.Content
                .ReadFromJsonAsync(CoreJson.Default.ListGitLabProjectDto, ct).ConfigureAwait(false) ?? [];
            projects.AddRange(batch.Select(d => new ProjectEntry(d.PathWithNamespace, d.Name, d.WebUrl, d.LastActivityAt)));
            page = response.Headers.TryGetValues("X-Next-Page", out var next) ? next.FirstOrDefault() : null;
        }

        return projects;
    }

    /// <summary>Expiry date (yyyy-mm-dd) of the token, or null when it has none or GitLab does not say.</summary>
    public async Task<string?> FetchTokenExpiryAsync(string gitLabUrl, string token, CancellationToken ct)
    {
        try
        {
            using var response = await SendAsync(ApiBase(gitLabUrl) + "personal_access_tokens/self", token, ct)
                .ConfigureAwait(false);
            var info = await response.Content.ReadFromJsonAsync(CoreJson.Default.TokenInfoDto, ct).ConfigureAwait(false);
            return info?.ExpiresAt;
        }
        catch (HttpRequestException e) when (e.StatusCode is not HttpStatusCode.Unauthorized)
        {
            return null; // older GitLab, or a token type without this endpoint: no expiry warning
        }
    }

    private async Task<HttpResponseMessage> SendAsync(string url, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("PRIVATE-TOKEN", token);
        var response = await http.SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            throw new TokenRejectedException();
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = response.StatusCode;
            response.Dispose();
            throw new HttpRequestException($"GitLab answered HTTP {(int)status}", null, status);
        }

        return response;
    }
}
