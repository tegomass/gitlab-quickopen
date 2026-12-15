using System.Net;
using QuickOpenForGitLab.Core;
using Xunit;

namespace QuickOpenForGitLab.Core.Tests;

public class ClientTests
{
    private static string P(string path) =>
        $$"""{"path_with_namespace":"{{path}}","name":"{{path.Split('/')[^1]}}","web_url":"https://gl.example/{{path}}","last_activity_at":"2026-12-01T00:00:00Z"}""";

    [Fact]
    public async Task Follows_pages_and_sends_the_token_in_a_header()
    {
        var fake = new FakeHttp(r =>
        {
            var page = System.Web.HttpUtility.ParseQueryString(r.RequestUri!.Query)["page"];
            var res = FakeHttp.Json(page == "1" ? $"[{P("a/one")},{P("a/two")}]" : $"[{P("b/three")}]");
            if (page == "1")
            {
                res.Headers.Add("X-Next-Page", "2");
            }

            return res;
        });
        using var http = new HttpClient(fake);

        var projects = await new GitLabClient(http).FetchProjectsAsync("https://gl.example/", "tok", true, TestContext.Current.CancellationToken);

        Assert.Equal(["a/one", "a/two", "b/three"], projects.Select(p => p.Path));
        Assert.All(fake.Requests, r => Assert.Equal("tok", r.Headers.GetValues("PRIVATE-TOKEN").Single()));
        Assert.StartsWith("https://gl.example/api/v4/projects?membership=true&simple=true", fake.Requests[0].RequestUri!.ToString());
        Assert.DoesNotContain("tok", fake.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_401_means_the_token_was_rejected()
    {
        using var http = new HttpClient(new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        await Assert.ThrowsAsync<TokenRejectedException>(
            () => new GitLabClient(http).FetchProjectsAsync("https://gl.example", "bad", true, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Token_expiry_is_optional()
    {
        using var http = new HttpClient(new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        Assert.Null(await new GitLabClient(http).FetchTokenExpiryAsync("https://gl.example", "t", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("http://127.0.0.1:8765", "http://127.0.0.1:8765")]
    [InlineData("http://127.0.0.1:8765/", "http://127.0.0.1:8765")]
    [InlineData(" https://q.example/k/KEY/ ", "https://q.example/k/KEY")]
    [InlineData("https://q.example/k/KEY/suggest?q={query}", "https://q.example/k/KEY")]
    [InlineData("https://q.example/k/KEY/go?q={query}", "https://q.example/k/KEY")]
    [InlineData("https://q.example/k/KEY/health", "https://q.example/k/KEY")]
    [InlineData("https://gopher.example/k/KEY", "https://gopher.example/k/KEY")]
    public void Accepts_any_url_the_service_shows(string pasted, string expected) =>
        Assert.Equal(expected, ServiceClient.NormalizeBase(pasted));

    [Fact]
    public async Task Service_search_reads_projects_and_warning()
    {
        var fake = new FakeHttp(_ => FakeHttp.Json(
            """{"query":"pgs","warning":"⚠ expires","projects":[{"path":"a/pgs-api","name":"pgs-api","web_url":"https://gl/a/pgs-api"}]}"""));
        using var http = new HttpClient(fake);

        var (projects, warning) = await new ServiceClient(http).SearchAsync("http://127.0.0.1:8765/", "pg s", TestContext.Current.CancellationToken);

        Assert.Equal("http://127.0.0.1:8765/projects?q=pg%20s", fake.Requests[0].RequestUri!.AbsoluteUri);
        Assert.Equal("⚠ expires", warning);
        Assert.Equal("https://gl/a/pgs-api", Assert.Single(projects).WebUrl);
    }

    [Fact]
    public async Task An_old_service_or_a_wrong_key_is_explained()
    {
        using var http = new HttpClient(new FakeHttp(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        var e = await Assert.ThrowsAsync<HttpRequestException>(
            () => new ServiceClient(http).SearchAsync("https://q.example/k/wrong", "x", TestContext.Current.CancellationToken));
        Assert.Contains("access key", e.Message);
    }

    [Fact]
    public void Go_url_escapes_the_project_path() =>
        Assert.Equal("https://q.example/k/K/go?q=group%2Fmy%20project",
                     ServiceClient.GoUrl("https://q.example/k/K/", "group/my project"));
}
