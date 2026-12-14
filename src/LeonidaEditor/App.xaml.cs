using System.IO;
using System.Windows;
using System.Windows.Threading;
using LeonidaEditor.Core;
using LeonidaEditor.ViewModels;

namespace LeonidaEditor;

public partial class App : Application
{
    private const string SingleInstanceName = "Local\\LeonidaEditor.SingleInstance";
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        // One copy per Windows user: two engines would fight over the PS5 transfer ports.
        _singleInstance = new Mutex(initiallyOwned: true, SingleInstanceName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("Leonida Editor is already open.", "Leonida Editor", MessageBoxButton.OK, MessageBoxImage.Information);
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += OnUnhandled;
        SettingsViewModel.ApplySaved();   // Fluent theme: System, Light or Dark
        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;
        if (Services.Smoke.Folder(e.Args) is { } smoke)
        {
            window.Width = 1280;
            window.Height = 820;
            window.Loaded += async (_, _) => await Services.Smoke.RunAsync(window, smoke);
        }
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Services.Smoke.Failures++;
        try
        {
            File.AppendAllText(Path.Combine(AppPaths.Logs, "app.log"), $"{DateTimeOffset.Now:O} {e.Exception}\n");
        }
        catch (IOException)
        {
            // nowhere to write; still show the message
        }

        if (MainWindow?.DataContext is MainViewModel vm)
        {
            vm.ShowError(e.Exception);
            e.Handled = true;
        }
    }
}
