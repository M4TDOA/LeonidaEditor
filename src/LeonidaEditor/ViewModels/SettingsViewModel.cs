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
