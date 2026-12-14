namespace LeonidaEditor.Core;

/// <summary>
/// Per-user folders under %LOCALAPPDATA%\LeonidaEditor. Nothing is written next
/// to the program, so it runs from a read-only or per-user install without
/// administrator rights.
/// </summary>
public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "LeonidaEditor");

    /// <summary>The engine's data: pairings, downloads, backups of every save.</summary>
    public static string EngineData => Ensure(Path.Combine(Root, "engine-data"));

    /// <summary>The embedded editor's browser profile (cookies, cache).</summary>

    public static string Logs => Ensure(Path.Combine(Root, "logs"));

    public static string Settings => Path.Combine(Ensure(Root), "settings.json");

    private static string Ensure(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }
}
