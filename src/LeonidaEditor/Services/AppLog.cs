using System.Globalization;
using System.IO;
using LeonidaEditor.Core;

namespace LeonidaEditor.Services;

/// <summary>logs/app.log: one line per problem the window caught. Never holds the engine token or save contents.</summary>
public static class AppLog
{
    private static readonly object Gate = new();

    public static void Write(string line)
    {
        try
        {
            lock (Gate)
            {
                File.AppendAllText(Path.Combine(AppPaths.Logs, "app.log"),
                    DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture) + " " + line + "\n");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // nowhere to write; the message on screen still shows
        }
    }
}
