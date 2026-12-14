using System.Text.Json;
using System.Text.Json.Nodes;

namespace LeonidaEditor.Core;

/// <summary>
/// The app's own settings, kept in %LOCALAPPDATA%\LeonidaEditor\settings.json. Unknown keys in the file
/// are kept when saving, so a newer version's settings survive an older one.
/// </summary>
public sealed class AppSettings
{
    private readonly string _path;
    private readonly JsonObject _data;

    private AppSettings(string path, JsonObject data)
    {
        _path = path;
        _data = data;
    }

    public static AppSettings Load() => Load(AppPaths.Settings);

    public static AppSettings Load(string path)
    {
        try
        {
            return new AppSettings(path, JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? []);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings(path, []);
        }
    }

    /// <summary>"System", "Light" or "Dark".</summary>
    public string Theme
    {
        get => (_data["theme"] as JsonValue)?.TryGetValue(out string? t) == true && t is "Light" or "Dark" ? t! : "System";
        set => _data["theme"] = value is "Light" or "Dark" ? value : "System";
    }

    /// <summary>Shows the edits the engine marks experimental: written the way the game writes them, not yet
    /// confirmed on a console. Off unless the user turns it on.</summary>
    public bool Experimental
    {
        get => (_data["experimental"] as JsonValue)?.TryGetValue(out bool on) == true && on;
        set => _data["experimental"] = value;
    }

    /// <summary>Ask GitHub once at start-up whether a newer version is out. On unless the user turns it off.</summary>
    public bool CheckForUpdates
    {
        get => (_data["checkUpdates"] as JsonValue)?.TryGetValue(out bool on) != true || on;
        set => _data["checkUpdates"] = value;
    }

    /// <summary>Writes the file; a failure is ignored (a setting that isn't remembered isn't worth an error).</summary>
    public void Save()
    {
        try
        {
            File.WriteAllText(_path, _data.ToJsonString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // not remembered
        }
    }
}
