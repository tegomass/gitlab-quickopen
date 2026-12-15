using System.Text.Json;

namespace QuickOpenForGitLab.Core;

/// <summary>How many times each project was opened (direct mode), in a local JSON file.</summary>
public sealed class UsageStore(string filePath)
{
    private readonly Lock _lock = new();
    private Dictionary<string, int> _counts = Load(filePath);

    public IReadOnlyDictionary<string, int> Counts => _counts;

    public void Record(string path)
    {
        lock (_lock)
        {
            var counts = new Dictionary<string, int>(_counts);
            var key = path.ToLowerInvariant();
            counts[key] = counts.GetValueOrDefault(key) + 1;
            _counts = counts; // swap: searches read without the lock
            AtomicFile.Write(filePath, JsonSerializer.Serialize(counts, CoreJson.Default.DictionaryStringInt32));
        }
    }

    private static Dictionary<string, int> Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), CoreJson.Default.DictionaryStringInt32) ?? [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

internal static class AtomicFile
{
    public static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content);
        File.Move(tmp, path, overwrite: true);
    }
}
