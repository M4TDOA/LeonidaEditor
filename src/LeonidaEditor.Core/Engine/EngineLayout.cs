namespace LeonidaEditor.Core.Engine;

/// <summary>
/// Where the bundled engine and its Python live next to LeonidaEditor.exe:
/// <code>
/// LeonidaEditor.exe
/// engine\engine\main.py      (Save Garage engine, from the submodule)
/// engine\ui\...              (its web editor)
/// python\python.exe          (embeddable CPython with the engine's packages)
/// </code>
/// </summary>
public sealed record EngineLayout(string PythonExe, string MainScript, string EngineRoot)
{
    public static EngineLayout? Find(string appDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(appDirectory);
        var root = Path.GetFullPath(appDirectory);

        var engineRoot = Path.Combine(root, "engine");
        var main = Path.Combine(engineRoot, "engine", "main.py");
        var python = Path.Combine(root, "python", OperatingSystem.IsWindows() ? "python.exe" : "bin/python3");

        // Both must sit inside the install folder: no following a path out of it.
        if (!IsInside(root, main) || !IsInside(root, python))
        {
            return null;
        }

        return File.Exists(main) && File.Exists(python)
            ? new EngineLayout(python, main, engineRoot)
            : null;
    }

    internal static bool IsInside(string root, string path)
    {
        var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(path);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return fullPath.StartsWith(fullRoot, comparison);
    }
}
