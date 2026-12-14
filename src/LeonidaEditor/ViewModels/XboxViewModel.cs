using System.Windows;
using System.Windows.Input;
using LeonidaEditor.Core.Engine;

namespace LeonidaEditor.ViewModels;

/// <summary>
/// Xbox Series X|S saves through Xbox cloud storage, using the Xbox app's
/// sign-in on this PC. The engine marks this experimental.
/// </summary>
public sealed class XboxViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private EngineState? _state;

    public XboxViewModel(MainViewModel shell)
    {
        _shell = shell;
        Steps = StepItem.Create("Sign in", "Download", "Edit", "Send back");
        StepItem.Advance(Steps, 1);

        OpenXboxAppCommand = shell.Command(async () => await shell.Client.XboxOpenAppAsync(), () => Supported && !Busy);
        CheckAccountCommand = shell.Command(async () => await shell.Client.XboxSignInAsync(), () => Supported && !Busy);
        ConnectCommand = shell.Command(ConnectAsync, () => Supported && !Busy && GameId is not null && !Connected);
        DownloadCommand = shell.Command(async () => await shell.Client.XboxDownloadAsync(), () => Supported && !Busy && Connected);
        OpenInEditorCommand = shell.Command(OpenInEditorAsync, () => Supported && !Busy && HasDownload);
        SendCommand = shell.Command(SendAsync, () => Supported && !Busy && Connected && Pending > 0);
        UndoSendCommand = shell.Command(UndoSendAsync, () => Supported && !Busy && CanRestore);
        OpenFolderCommand = shell.Command(async () => await shell.Client.XboxOpenFolderAsync("download"), () => HasDownload);
    }

    public IReadOnlyList<StepItem> Steps { get; }

    public ICommand OpenXboxAppCommand { get; }
    public ICommand CheckAccountCommand { get; }
    public ICommand ConnectCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand OpenInEditorCommand { get; }
    public ICommand SendCommand { get; }
    public ICommand UndoSendCommand { get; }
    public ICommand OpenFolderCommand { get; }

    private XboxCloudInfo? Info => _state?.Xbox;

    public bool Busy => _state?.JobRunning ?? false;
    public bool Supported => Info?.Supported ?? OperatingSystem.IsWindows();
    public string? Gamertag => Info?.Gamertag is { Length: > 0 } g ? g : null;
    public string? GameId => Info?.Games.FirstOrDefault()?.Id;
    public bool GameMissing => Gamertag is not null && GameId is null;
    public bool Connected => Info?.Connected ?? false;
    public bool HasDownload => Info?.Batch is not null;
    public int Pending => Info?.Pending ?? 0;
    public bool CanRestore => Info?.CanRestore ?? false;
    public IReadOnlyList<XboxSave> Saves => Info?.Saves ?? [];

    public string AccountText => Gamertag is { } g
        ? Connected ? $"{g}, connected to Grand Theft Auto VI" : $"{g}"
        : "Not checked yet";

    public string TransferText => Info?.TransferStatus switch
    {
        "verified" => "Last send was read back from the cloud and verified.",
        "running" => "Sending now.",
        "error" => "The last send didn't finish. Your pre-send backup is kept; use Undo last send if the game shows a problem.",
        _ => "",
    };

    public string PendingText => Pending switch
    {
        0 => "No edited saves waiting to be sent.",
        1 => "1 edited save is ready to send.",
        _ => $"{Pending} edited saves are ready to send.",
    };

    public void Refresh(EngineState state)
    {
        _state = state;
        var step = Pending > 0 ? 4 : HasDownload ? 3 : Gamertag is not null ? 2 : 1;
        StepItem.Advance(Steps, step);
        OnAllPropertiesChanged();
    }

    private async Task ConnectAsync()
    {
        var answer = MessageBox.Show(
            Application.Current.MainWindow,
            $"Use the Xbox account {Gamertag} for Grand Theft Auto VI?\n\nLeonida Editor reads and writes this account's cloud saves only when you ask it to.",
            "Use this Xbox account",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK && GameId is { } id)
        {
            await _shell.Client.XboxConfirmAsync(id);
        }
    }

    private async Task OpenInEditorAsync()
    {
        await _shell.Client.XboxOpenEditorAsync();
        _shell.Show("Opening your Xbox saves. They appear under Saves when they're ready.");
        _shell.Navigate(Page.Saves);
    }

    private async Task SendAsync()
    {
        var answer = MessageBox.Show(
            Application.Current.MainWindow,
            $"Send {Pending} edited save(s) to Xbox cloud storage for {Gamertag}?\n\n"
            + "Leonida Editor backs up the cloud first, replaces only the saves you edited, and reads them back to check. "
            + "Close GTA VI on the console before sending, and let the console sync afterwards.\n\n"
            + "This is experimental. Keep the backup until you've checked the save loads.",
            "Send to Xbox cloud",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning,
            MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
        {
            await _shell.Client.XboxUploadAsync();
        }
    }

    private async Task UndoSendAsync()
    {
        var answer = MessageBox.Show(
            Application.Current.MainWindow,
            "Put back the cloud saves exactly as they were before the last send?",
            "Undo last send",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        if (answer == MessageBoxResult.OK)
        {
            await _shell.Client.XboxRestoreAsync();
        }
    }
}
