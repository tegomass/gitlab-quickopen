using System.Text.Json;
using QuickOpenForGitLab.Core;
using Xunit;

namespace QuickOpenForGitLab.Core.Tests;

public class RankingTests
{
    private static readonly JsonElement Cases =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ranking_cases.json"))).RootElement;

    public static TheoryData<int> CaseIndexes()
    {
        var data = new TheoryData<int>();
        for (var i = 0; i < Cases.GetProperty("cases").GetArrayLength(); i++)
        {
            data.Add(i);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CaseIndexes))]
    public void Same_results_and_scores_as_the_python_service(int index)
    {
        var projects = Cases.GetProperty("projects").EnumerateArray()
            .Select(p => new ProjectEntry(p.GetProperty("path").GetString()!, p.GetProperty("name").GetString()!, "",
                                          p.GetProperty("last_activity_at").GetString()))
            .ToList();
        var c = Cases.GetProperty("cases")[index];
        var usage = c.GetProperty("usage").EnumerateObject().ToDictionary(u => u.Name, u => u.Value.GetInt32());
        var expected = c.GetProperty("expected").EnumerateArray()
            .Select(e => $"{e[0].GetString()} {e[1].GetInt32()}").ToList();

        var got = Ranking.Search(projects, c.GetProperty("query").GetString()!, Cases.GetProperty("limit").GetInt32(), usage)
            .Select(r => $"{r.Project.Path} {r.Score}").ToList();

        Assert.Equal(expected, got);
    }

    [Theory]
    [InlineData("PricingGridService", new[] { "pricing", "grid", "service" })]
    [InlineData("a/b-c_d.e f", new[] { "a", "b", "c", "d", "e", "f" })]
    [InlineData("HTTPServer", new[] { "http", "server" })]
    [InlineData("etl.pipelines_v2", new[] { "etl", "pipelines", "v2" })]
    public void Words_split_like_python(string text, string[] words) => Assert.Equal(words, Ranking.WordsOf(text));

    [Fact]
    public void Usage_bonus_is_capped_below_a_tier() => Assert.Equal(49, Ranking.UsageBonus(1_000_000));
}
