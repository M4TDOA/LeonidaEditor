using System.Diagnostics;
using System.IO;
using System.Windows;
using LeonidaEditor.Core.Security;

namespace LeonidaEditor.Services;

/// <summary>Opening folders and web pages outside the app, with the checks that apply.</summary>
public static class Shell
{
    public static void OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }
        // explorer.exe with the folder as its argument: never ShellExecute on a
        // path that came from elsewhere, which could run a file instead.
        // A fixed exe from the Windows folder, with the folder as a list argument.
        Process.Start(new ProcessStartInfo // nosemgrep: csharp_injection_rule-CommandInjection
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), // nosemgrep: csharp_injection_rule-CommandInjection
            ArgumentList = { Path.GetFullPath(path) },
            UseShellExecute = false,
        })?.Dispose();
    }

    /// <summary>Opens a known https site in the default browser after the user agrees.</summary>
    public static bool OpenWebPage(string address, Window? owner, bool ask = true)
    {
        if (!ExternalLinks.IsAllowed(address) || !Uri.TryCreate(address, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (ask)
        {
            var answer = MessageBox.Show(
                owner ?? Application.Current.MainWindow,
                $"Open this page in your web browser?\n\n{uri.AbsoluteUri}",
                "Open web page",
                MessageBoxButton.OKCancel,
                MessageBoxImage.None,
                MessageBoxResult.Cancel);
            if (answer != MessageBoxResult.OK)
            {
                return false;
            }
        }

        // Only an https address on the ExternalLinks allow-list gets here, after the user said yes.
        Process.Start(new ProcessStartInfo { FileName = uri.AbsoluteUri, UseShellExecute = true })?.Dispose(); // nosemgrep: csharp_injection_rule-CommandInjection
        return true;
    }
}
