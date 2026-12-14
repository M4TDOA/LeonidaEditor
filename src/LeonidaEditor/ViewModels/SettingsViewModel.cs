using System.Windows;
using System.Windows.Input;
using LeonidaEditor.Core;
using LeonidaEditor.Services;

namespace LeonidaEditor.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private string _theme = "System";

    public SettingsViewModel(MainViewModel shell)
    {
        _shell = shell;
        _theme = LoadTheme();
        OpenDataFolderCommand = new RelayCommand(_ => Shell.OpenFolder(AppPaths.EngineData));
        OpenLogsFolderCommand = new RelayCommand(_ => Shell.OpenFolder(AppPaths.Logs));
        OpenLinkCommand = new RelayCommand(p =>
        {
            if (p is string address)
            {
                Shell.OpenWebPage(address, null);
            }
        });
        CopyDiagnosticsCommand = new RelayCommand(_ => CopyDiagnostics());
        OpenUpdateCommand = new RelayCommand(_ =>
        {
            if (_shell.Update is { } u)
            {
                Shell.OpenWebPage(u.PageUrl, null);
            }
        });
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Update))
            {
                OnPropertyChanged(nameof(UpdateText));
                OnPropertyChanged(nameof(HasUpdate));
            }
        };
    }

    public ICommand CopyDiagnosticsCommand { get; }
    public ICommand OpenUpdateCommand { get; }

    public bool HasUpdate => _shell.Update is not null;
    public string UpdateText => _shell.Update is { } u ? $"Version {u.Version} is out." : "";

    public bool CheckForUpdates
    {
        get => AppSettings.Load().CheckForUpdates;
        set
        {
            var settings = AppSettings.Load();
            settings.CheckForUpdates = value;
            settings.Save();
            OnPropertyChanged();
        }
    }

    private void CopyDiagnostics()
    {
        static string Tail(string path)
        {
            try
            {
                using var stream = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
                stream.Seek(Math.Max(0, stream.Length - 64 * 1024), System.IO.SeekOrigin.Begin);
                using var reader = new System.IO.StreamReader(stream);
                return reader.ReadToEnd();
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
            {
                return "(not found)";
            }
        }
        var text = Diagnostics.Build(
            $"{AppVersion}, engine {EngineVersion}",
            _shell.EngineStatus,
            Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64-bit" : ""),
            [("engine.log", Tail(System.IO.Path.Combine(AppPaths.Logs, "engine.log"))), ("app.log", Tail(System.IO.Path.Combine(AppPaths.Logs, "app.log")))]);
        try
        {
            Clipboard.SetText(text);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            _shell.Show("Windows didn't let the app use the clipboard just now (another app has it open). Try again.", MessageKind.Warning);
            return;
        }
        _shell.Show("Diagnostics copied. Personal details (IP addresses, account numbers, tokens, your Windows name) were taken out. Paste them into your bug report.", MessageKind.Success);
    }

    public IReadOnlyList<string> Themes { get; } = ["System", "Light", "Dark"];

    public string Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value))
            {
                Apply(value);
                Save(value);
            }
        }
    }

    public string AppVersion => _shell.AppVersion;
    public string EngineVersion => _shell.EngineVersion;
    public string DataFolder => AppPaths.EngineData;

    public ICommand OpenDataFolderCommand { get; }
    public ICommand OpenLogsFolderCommand { get; }
    public ICommand OpenLinkCommand { get; }

    public void Refresh() => OnPropertyChanged(nameof(EngineVersion));

    public static void ApplySaved() => Apply(LoadTheme());

    private static void Apply(string theme) =>
        Application.Current.ThemeMode = theme switch
        {
            "Light" => ThemeMode.Light,
            "Dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };

    private static string LoadTheme() => AppSettings.Load().Theme;

    private static void Save(string theme)
    {
        var settings = AppSettings.Load();
        settings.Theme = theme;
        settings.Save();
    }

    public bool Experimental
    {
        get => _shell.Experimental;
        set
        {
            if (_shell.Experimental != value)
            {
                if (value && System.Windows.MessageBox.Show(
                        System.Windows.Application.Current.MainWindow,
                        "Turn on experimental edits?\n\nThese are written the way the game writes them, but nobody has confirmed them on a console yet. "
                        + "Keep a backup, change one thing at a time, and load the save in the game before you change more.",
                        "Experimental edits", System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Warning,
                        System.Windows.MessageBoxResult.Cancel) != System.Windows.MessageBoxResult.OK)
                {
                    OnPropertyChanged();
                    return;
                }
                _shell.Experimental = value;
                var settings = AppSettings.Load();
                settings.Experimental = value;
                settings.Save();
                OnPropertyChanged();
            }
        }
    }
}
