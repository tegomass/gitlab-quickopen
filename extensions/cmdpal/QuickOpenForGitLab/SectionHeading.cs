using System.Text.Json.Nodes;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace QuickOpenForGitLab;

/// <summary>
/// A heading in the settings form. The toolkit only draws settings, so this is a setting with no input and no value:
/// it saves nothing meaningful and ignores what the form sends back.
/// </summary>
internal sealed class SectionHeading(string key, string title, string description) : Setting<string>(key, title, description, string.Empty)
{
    public override Dictionary<string, object> ToDictionary()
    {
        var items = new List<Dictionary<string, object>>
        {
            new() { { "type", "TextBlock" }, { "text", Label }, { "weight", "Bolder" }, { "size", "Medium" }, { "wrap", true } },
        };
        if (!string.IsNullOrEmpty(Description))
        {
            items.Add(new() { { "type", "TextBlock" }, { "text", Description }, { "isSubtle", true }, { "size", "Small" }, { "spacing", "Small" }, { "wrap", true } });
        }

        return new()
        {
            { "type", "Container" },
            { "items", items },
            { "separator", true },
            { "spacing", "ExtraLarge" },
        };
    }

    public override void Update(JsonObject payload)
    {
    }

    public override string ToState() => $"\"{Key}\": \"\"";
}
