using System.Text.Json.Serialization;

namespace QuickOpenForGitLab.Core;

// Source-generated JSON (the extension is trimmed / AOT-compiled: no reflection).
internal sealed record GitLabProjectDto(
    [property: JsonPropertyName("path_with_namespace")] string PathWithNamespace,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("web_url")] string WebUrl,
    [property: JsonPropertyName("last_activity_at")] string? LastActivityAt);

internal sealed record TokenInfoDto([property: JsonPropertyName("expires_at")] string? ExpiresAt);

internal sealed record ServiceProjectDto(
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("web_url")] string WebUrl);

internal sealed record ServiceResponseDto(
    [property: JsonPropertyName("warning")] string? Warning,
    [property: JsonPropertyName("projects")] List<ServiceProjectDto> Projects);

internal sealed record CachedProjectDto(string Path, string Name, string WebUrl, string? LastActivityAt);

internal sealed record CacheFileDto(
    string GitLabUrl, bool Membership, DateTimeOffset RefreshedAt, string? TokenExpiresAt, List<CachedProjectDto> Projects);

[JsonSerializable(typeof(List<GitLabProjectDto>))]
[JsonSerializable(typeof(TokenInfoDto))]
[JsonSerializable(typeof(ServiceResponseDto))]
[JsonSerializable(typeof(CacheFileDto))]
[JsonSerializable(typeof(Dictionary<string, int>))]
internal sealed partial class CoreJson : JsonSerializerContext
{
}
