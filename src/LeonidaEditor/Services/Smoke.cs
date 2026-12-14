using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LeonidaEditor.ViewModels;

namespace LeonidaEditor.Services;

/// <summary>
/// <c>LeonidaEditor.exe --smoke &lt;folder&gt;</c>: starts the app as usual, waits for the engine, opens every
/// page in the light and the dark theme, saves a PNG of each, and exits. Exit code 1 if anything threw or
/// the engine never started. The Windows build runs it on the packaged app, so every release has been
/// opened and looked at on a real Windows machine. Nothing is saved to the user's settings.
/// </summary>
public static class Smoke
{
    public static int Failures { get; set; }

    public static string? Folder(string[] args)
    {
        var i = Array.IndexOf(args, "--smoke");
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    public static async Task RunAsync(Window window, string folder)
    {
        Directory.CreateDirectory(folder);
        var vm = (MainViewModel)window.DataContext;
        var log = new List<string>();
        var started = DateTime.UtcNow;
        while (vm.EngineStatus != "Engine running" && DateTime.UtcNow - started < TimeSpan.FromSeconds(60))
        {
            await Task.Delay(500);
        }
        log.Add($"engine: {vm.EngineStatus} after {(DateTime.UtcNow - started).TotalSeconds:0.0} s");
        if (vm.EngineStatus != "Engine running")
        {
            Failures++;
        }

        foreach (var theme in new[] { ThemeMode.Light, ThemeMode.Dark })
        {
            Application.Current.ThemeMode = theme;
            foreach (var entry in vm.Nav)
            {
                vm.Navigate(entry.Page);
                await Task.Delay(1200);
                var name = $"{(theme == ThemeMode.Light ? "light" : "dark")}-{entry.Page.ToString().ToLowerInvariant()}.png";
                Save(window, Path.Combine(folder, name));
                log.Add($"{name}: shown");
            }
        }
        log.Add($"failures: {Failures}");
        await File.WriteAllLinesAsync(Path.Combine(folder, "smoke.log"), log);
        Application.Current.Shutdown(Failures == 0 ? 0 : 1);
    }

    private static void Save(Window window, string path)
    {
        var content = (FrameworkElement)window.Content;
        var dpi = VisualTreeHelper.GetDpi(window);
        var bmp = new RenderTargetBitmap(
            (int)(content.ActualWidth * dpi.DpiScaleX), (int)(content.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        // the window background, then the page on top (a bare render has no theme background)
        var host = new DrawingVisual();
        using (var dc = host.RenderOpen())
        {
            // The window is backed by Mica, which a capture can't see: paint the theme's base colour instead, as Windows would.
            var dark = Application.Current.ThemeMode == ThemeMode.Dark;
            dc.DrawRectangle(new SolidColorBrush(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3)), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
            dc.DrawRectangle(new VisualBrush(content), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
        }
        bmp.Render(host);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var file = File.Create(path);
        png.Save(file);
    }
}
