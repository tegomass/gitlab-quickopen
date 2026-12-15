using QuickOpenForGitLab.Core;
using Xunit;

namespace QuickOpenForGitLab.Core.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("gqo-tests").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Usage_counts_survive_a_restart()
    {
        var file = Path.Combine(_dir, "usage.json");
        new UsageStore(file).Record("Group/Project");
        var again = new UsageStore(file);
        again.Record("group/project");
        Assert.Equal(2, new UsageStore(file).Counts["group/project"]);
    }

    [Fact]
    public void A_corrupt_usage_file_starts_empty()
    {
        var file = Path.Combine(_dir, "usage.json");
        File.WriteAllText(file, "{not json");
        Assert.Empty(new UsageStore(file).Counts);
    }

    [Fact]
    public async Task Cache_refreshes_saves_and_reloads()
    {
        var fake = new FakeHttp(r => r.RequestUri!.AbsolutePath.EndsWith("/self", StringComparison.Ordinal)
            ? FakeHttp.Json("""{"expires_at":"2027-12-15"}""")
            : FakeHttp.Json("""[{"path_with_namespace":"a/b","name":"b","web_url":"https://gl/a/b","last_activity_at":null}]"""));
        using var http = new HttpClient(fake);
        var file = Path.Combine(_dir, "projects.json");
        using var cache = new ProjectCache(new GitLabClient(http), file, TimeSpan.FromHours(1));

        Assert.True(cache.IsStale("https://gl", true, DateTimeOffset.UtcNow));
        Assert.True(await cache.RefreshAsync("https://gl", "t", true, TestContext.Current.CancellationToken));
        Assert.False(cache.IsStale("https://gl", true, DateTimeOffset.UtcNow));
        Assert.True(cache.IsStale("https://gl", false, DateTimeOffset.UtcNow)); // other settings
        Assert.True(cache.IsStale("https://gl", true, DateTimeOffset.UtcNow.AddHours(2))); // too old

        using var reloaded = new ProjectCache(new GitLabClient(http), file, TimeSpan.FromHours(1));
        Assert.Equal("a/b", Assert.Single(reloaded.Projects).Path);
        Assert.Equal("2027-12-15", reloaded.TokenExpiresAt);
        Assert.DoesNotContain("\"t\"", File.ReadAllText(file)); // the token is never cached
    }

    [Fact]
    public async Task A_rejected_token_keeps_the_old_list_and_says_so()
    {
        using var http = new HttpClient(new FakeHttp(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized)));
        using var cache = new ProjectCache(new GitLabClient(http), Path.Combine(_dir, "p.json"), TimeSpan.FromHours(1));
        Assert.False(await cache.RefreshAsync("https://gl", "revoked", true, TestContext.Current.CancellationToken));
        Assert.True(cache.TokenRejected);
    }

    [Theory]
    [InlineData(false, "2027-12-15", 365, null)]
    [InlineData(false, "2026-12-29", 14, "⚠ quickopen-for-gitlab: token expires in 14 days, renew it")]
    [InlineData(false, null, null, null)]
    [InlineData(true, "2027-12-15", 365, "⚠ quickopen-for-gitlab: token invalid or revoked, renew it")]
    public void Warnings_match_the_service(bool rejected, string? expires, int? days, string? expected)
    {
        var today = new DateOnly(2026, 12, 15);
        Assert.Equal(days, Warnings.DaysLeft(expires, today));
        Assert.Equal(expected, Warnings.For(rejected, expires, today));
    }
}
