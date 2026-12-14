using System.Text.Json.Nodes;

namespace LeonidaEditor.Core;

public sealed record AvailableUpdate(string Version, string PageUrl);

/// <summary>
/// Settings → "Check for updates": one request to GitHub's public API for the newest published release of
/// this project. No account, no identifier, nothing else sent. The app only says a new version is out and
/// offers its download page; it never downloads or runs anything by itself.
/// </summary>
public static class UpdateCheck
{
    public const string LatestUrl = "https://api.github.com/repos/M4TDOA/LeonidaEditor/releases/latest";
    public const string ReleasesPage = "https://github.com/M4TDOA/LeonidaEditor/releases/latest";

    /// <summary>The newer release in GitHub's answer, or null when there's none (or the answer is odd).</summary>
    public static AvailableUpdate? Newer(JsonNode? latest, string current)
    {
        if (latest?["tag_name"] is not JsonValue tagNode || !tagNode.TryGetValue(out string? tag)
            || latest["draft"]?.GetValue<bool>() == true || latest["prerelease"]?.GetValue<bool>() == true)
        {
            return null;
        }
        if (!Version.TryParse(Clean(tag), out var theirs) || !Version.TryParse(Clean(current), out var ours) || theirs <= ours)
        {
            return null;
        }
        var page = latest["html_url"] is JsonValue u && u.TryGetValue(out string? url)
                   && url.StartsWith("https://github.com/M4TDOA/LeonidaEditor/", StringComparison.Ordinal) ? url : ReleasesPage;
        return new AvailableUpdate(Clean(tag), page);
    }

    private static string Clean(string v)
    {
        v = v.Trim().TrimStart('v', 'V');
        var plus = v.IndexOfAny(['+', '-']);
        return plus > 0 ? v[..plus] : v;
    }
}
