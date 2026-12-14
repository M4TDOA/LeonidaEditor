using System.Text;
using System.Text.RegularExpressions;

namespace LeonidaEditor.Core;

/// <summary>
/// The text behind Settings → Copy diagnostics: versions, engine status and the end of the logs, with
/// anything personal taken out first (IP addresses, e-mail addresses, long account numbers such as an
/// Xbox XUID, tokens and keys, and the Windows user name in paths). Nothing is sent anywhere: it goes
/// to the clipboard, for the user to paste into a bug report if they want to.
/// </summary>
public static partial class Diagnostics
{
    public static string Build(string appVersion, string engineStatus, string os, IEnumerable<(string Name, string Text)> logs, int linesPerLog = 60)
    {
        ArgumentNullException.ThrowIfNull(logs);
        var sb = new StringBuilder();
        sb.AppendLine("Leonida Editor diagnostics");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"App: {appVersion}");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Windows: {os}");
        sb.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Engine: {engineStatus}");
        foreach (var (name, text) in logs)
        {
            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            sb.AppendLine().AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"--- {name} (last {Math.Min(linesPerLog, lines.Length)} lines) ---");
            foreach (var line in lines.Skip(Math.Max(0, lines.Length - linesPerLog)))
            {
                sb.AppendLine(line);
            }
        }
        return Redact(sb.ToString());
    }

    public static string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = UserPath().Replace(text, @"$1<user>");
        text = Email().Replace(text, "<email>");
        text = Secret().Replace(text, "$1=<hidden>");
        text = Bearer().Replace(text, "$1 <hidden>");
        text = Ipv4().Replace(text, "<ip>");
        text = Ipv6().Replace(text, "<ip>");
        text = LongNumber().Replace(text, "<number>");
        text = LongHex().Replace(text, "<hidden>");
        return text;
    }

    [GeneratedRegex(@"((?:[A-Za-z]:)?[\\/](?:Users|home)[\\/])[^\\/\s""']+", RegexOptions.IgnoreCase)]
    private static partial Regex UserPath();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?i)\b(token|key|secret|password|cookie|session|auth|xuid|gamertag|psn|account|user)[""']?\s*[:=]\s*[""']?[^\s""',;}]+")]
    private static partial Regex Secret();

    [GeneratedRegex(@"(?i)\b(bearer|XBL3\.0)\s+\S+")]
    private static partial Regex Bearer();

    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b")]
    private static partial Regex Ipv4();

    [GeneratedRegex(@"(?i)\b(?:[0-9a-f]{1,4}:){2,7}[0-9a-f]{0,4}\b")]
    private static partial Regex Ipv6();

    [GeneratedRegex(@"\b\d{10,}\b")]
    private static partial Regex LongNumber();

    [GeneratedRegex(@"(?i)\b[0-9a-f]{24,}\b")]
    private static partial Regex LongHex();
}
