using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http;
using System.Windows.Input;
using LeonidaEditor.Core.Engine;
using LeonidaEditor.Services;

namespace LeonidaEditor.ViewModels;

public sealed class Ps5ViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private EngineState? _state;
    private string _hostInput = string.Empty;
    private bool _searched;

    public Ps5ViewModel(MainViewModel shell)
    {
        _shell = shell;
        Steps = StepItem.Create("Connect", "Download", "Edit", "Send back");
        StepItem.Advance(Steps, 1);

        SignInCommand = shell.Command(async () => await shell.Client.SignInGarlicAsync(), () => !SignedIn && !SigningIn);
        CancelSignInCommand = shell.Command(async () => await shell.Client.CancelSignInGarlicAsync(), () => SigningIn);
        OpenSignInPageCommand = new RelayCommand(_ =>
        {
            if (SignInLink is { } link && !Shell.OpenWebPage(link, null, ask: false))
            {
                shell.Show("That sign-in address isn't one Leonida Editor recognises, so it wasn't opened.", MessageKind.Warning);
            }
        }, () => SignInLink is not null);

        SearchCommand = shell.Command(SearchAsync, () => !Busy);
        UseHostCommand = shell.Command(() => UseHostAsync(HostInput), () => !Busy && IsValidHost(HostInput));
        UseLastCommand = shell.Command(UseLastAsync, () => !Busy);
        PairCommand = shell.Command(async () => await shell.Client.PairAsync(), () => !Busy && Console is not null && !Paired && SignedIn);
        DownloadCommand = shell.Command(async () => await shell.Client.DownloadAsync(), () => !Busy && Paired && SignedIn);
        EditCommand = new RelayCommand(_ => shell.Navigate(Page.Saves), () => HasSession);
        SendBackCommand = shell.Command(OpenSendAsync, () => !Busy && ReadyToUpload && !SendOpen);
        PackCommand = shell.Command(async () => await shell.Client.SendPrepAsync(), () => !Busy && Gate is SendGate.NeedsPacking or SendGate.PackFailed);
        RecheckCommand = shell.Command(() => CheckAsync(force: true), () => !Busy);
        SendCommand = shell.Command(SendAsync, () => CanSend);
        UndoAllCommand = shell.Command(UndoAllAsync, () => !Busy && ReadyToUpload);
        CloseSendCommand = new RelayCommand(_ => { SendOpen = false; Understood = false; Deleted = false; }, () => !Busy);
    }

    // ---- Send back. The PS5 save is deleted only once the edited save is packed here, its
    // backup is confirmed and GarlicSaves can give out transfer keys (SendBack.Evaluate).
    private bool _sendOpen;
    private bool _understood;
    private bool _deleted;
    private bool _ipv4;
    private bool _mainIpv6;
    private bool _overwrite;
    private System.Text.Json.Nodes.JsonNode? _keyCheck;
    private DateTime _lastBackupCheck;
    private DateTime _lastKeyCheck;
    private bool _checking;

    public ObservableCollection<AccountChoice> Accounts { get; } = [];
    public bool ChoosingAccount => Accounts.Count > 0;
    public string AccountQuestion => Accounts.Select(a => a.Account.Title).Distinct().Count() > 1
        ? "This PS5 has more than one copy of GTA VI. Pick the account and copy to edit. Saves go back to the copy they came from."
        : "These accounts each have a GTA VI save on this PS5. Pick the one to edit.";

    public ICommand PackCommand { get; }
    public ICommand RecheckCommand { get; }
    public ICommand SendCommand { get; }
    public ICommand UndoAllCommand { get; }
    public ICommand CloseSendCommand { get; }

    public bool SendOpen
    {
        get => _sendOpen;
        private set
        {
            if (SetProperty(ref _sendOpen, value))
            {
                OnAllPropertiesChanged();
            }
        }
    }

    public SendGate Gate => _state is null ? SendGate.NothingToSend : SendBack.Evaluate(_state, _keyCheck);

    public bool GateReady => Gate == SendGate.Ready;

    public string GateTitle => Gate switch
    {
        SendGate.Packing => "Getting your save ready\u2026",
        SendGate.NeedsPacking => "Your save needs packing first",
        SendGate.PackFailed => "Packing didn't finish",
        SendGate.CheckingBackup => "Checking your backup\u2026",
        SendGate.KeysBusy => "Waiting for GarlicSaves",
        SendGate.Ready => "Your save is ready to send",
        _ => "Nothing to send yet",
    };

    public string GateText => Gate switch
    {
        SendGate.Packing => "Your edited save is packed on this PC first. Keep the save on your PS5 for now.",
        SendGate.NeedsPacking => "Select Get it ready. Nothing on your PS5 changes yet.",
        SendGate.PackFailed => "Keep the save on your PS5. " + (Job?.ErrorCode is { } code ? ErrorText.Describe(code, Job?.ErrorDetail) + " " : "") + "Then select Try again.",
        SendGate.CheckingBackup => "Your original save and its backup are checked before you delete anything.",
        SendGate.KeysBusy => SendBack.KeysText(_keyCheck),
        SendGate.Ready => "Packed on this PC, with your original and a backup kept here. If sending fails, you can send it again.",
        _ => "Edit a save first. Your edits wait here until you send them.",
    };

    public bool ShowPack => Gate is SendGate.NeedsPacking or SendGate.PackFailed;
    public string PackText => Gate == SendGate.PackFailed ? "Try again" : "Get it ready";
    public bool ShowRecheck => Gate is SendGate.KeysBusy or SendGate.CheckingBackup;

    public bool Understood
    {
        get => _understood;
        set { if (SetProperty(ref _understood, value)) { OnPropertyChanged(nameof(CanSend)); OnPropertyChanged(nameof(DeleteStepVisible)); } }
    }

    public bool Deleted
    {
        get => _deleted;
        set { if (SetProperty(ref _deleted, value)) { OnPropertyChanged(nameof(CanSend)); } }
    }

    public bool Ipv4 { get => _ipv4; set => SetProperty(ref _ipv4, value); }
    public bool MainIpv6 { get => _mainIpv6; set => SetProperty(ref _mainIpv6, value); }

    public bool Overwrite
    {
        get => _overwrite;
        set
        {
            if (SetProperty(ref _overwrite, value))
            {
                OnPropertyChanged(nameof(CanSend));
                OnPropertyChanged(nameof(DeleteStepVisible));
                OnPropertyChanged(nameof(UnderstandText));
            }
        }
    }

    public string UnderstandText => Overwrite
        ? "I understand. My original save and a backup stay on this PC."
        : "I understand. I delete the save on my PS5 only at the next step, right before I send.";

    public bool DeleteStepVisible => GateReady && Understood && !Overwrite;

    public bool CanSend => !Busy && GateReady && Understood && (Deleted || Overwrite);

    public bool Sending => Job is { Kind: "upload" } && Busy;

    private JobInfo? Job => _state?.Job;

    private async Task OpenSendAsync()
    {
        Understood = false;
        Deleted = false;
        SendOpen = true;
        await CheckAsync(force: true);
        if (Gate == SendGate.NeedsPacking)
        {
            await _shell.Client.SendPrepAsync();
            await _shell.RefreshAsync();
        }
    }

    /// <summary>Asks the engine to check the backup, and GarlicSaves for transfer keys. At most every 20 s
    /// (backup) and 60 s (keys) on its own; Check again does both now.</summary>
    private async Task CheckAsync(bool force)
    {
        if (_checking || !SendOpen)
        {
            return;
        }
        _checking = true;
        try
        {
            var now = DateTime.UtcNow;
            if (force || (_state?.BackupReady != true && now - _lastBackupCheck > TimeSpan.FromSeconds(20)))
            {
                _lastBackupCheck = now;
                var verified = await _shell.Client.GetStateAsync(verifyBackup: true);
                Apply(verified);
            }
            if (force || (_keyCheck?["ready"]?.GetValue<bool>() != true && now - _lastKeyCheck > TimeSpan.FromSeconds(60)))
            {
                _lastKeyCheck = now;
                _keyCheck = await _shell.Client.KeyCheckAsync();
                OnAllPropertiesChanged();
            }
        }
        finally
        {
            _checking = false;
        }
    }

    private async Task SendAsync()
    {
        var options = new SendOptions(Ipv4, MainIpv6, Overwrite);
        await _shell.Client.UploadAsync(options);
        Deleted = false;
        _shell.Show("Now on your PS5: Settings \u203a System \u203a System Software \u203a Data Transfer, pick Leonida Editor, then Start Transfer.");
        await _shell.RefreshAsync();
    }

    private async Task UndoAllAsync()
    {
        var answer = System.Windows.MessageBox.Show(
            System.Windows.Application.Current.MainWindow,
            "Undo every edit on every downloaded save?\n\nThe saves go back to exactly how they were downloaded. Nothing on your PS5 changes.",
            "Undo all edits", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.No);
        if (answer == System.Windows.MessageBoxResult.Yes)
        {
            await _shell.Client.RestoreAllAsync(_state?.SelectionId);
            Understood = false;
            Deleted = false;
            await _shell.RefreshAsync();
            _shell.Show("Every edit undone.", MessageKind.Success);
        }
    }

    public IReadOnlyList<StepItem> Steps { get; }

    public ObservableCollection<FoundConsole> Found { get; } = [];

    public ICommand SignInCommand { get; }
    public ICommand CancelSignInCommand { get; }
    public ICommand OpenSignInPageCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand UseHostCommand { get; }
    public ICommand UseLastCommand { get; }
    public ICommand PairCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SendBackCommand { get; }

    public string HostInput
    {
        get => _hostInput;
        set => SetProperty(ref _hostInput, value.Trim());
    }

    public bool Busy => _state?.JobRunning ?? false;

    public bool SignedIn => _state?.GarlicSignedIn ?? false;
    public string SignedInText => _state?.GarlicUser is { Length: > 0 } u ? $"Signed in as {u}" : "Signed in";
    public bool SigningIn => _state?.GarlicSignInStatus is "waiting" or "starting" or "polling" or "pending" || SignInCode is not null;
    public string? SignInCode => SignedIn ? null : _state?.GarlicSignInCode;
    public string? SignInLink => SignedIn ? null : _state?.GarlicSignInLink;

    public ConsoleInfo? Console => _state?.Console;
    public string ConsoleText => Console is { } c
        ? $"{c.Name} at {c.Host}, system software {c.FirmwareText}"
        : "No PS5 chosen yet";
    public bool ConsoleOnOtherSubnet => Console is { SameSubnet: false };
    public bool Paired => _state?.Paired ?? false;
    public bool HasSession => _state?.HasSession ?? false;
    public bool ReadyToUpload => _state?.ReadyToUpload ?? false;
    public bool NothingFound => _searched && Found.Count == 0;

    public void Refresh(EngineState state)
    {
        Apply(state);
        if (SendOpen && Gate is SendGate.CheckingBackup or SendGate.KeysBusy)
        {
            _ = CheckSafelyAsync();
        }
    }

    private void Apply(EngineState state)
    {
        _state = state;
        var choices = state.AccountChoices;
        if (!choices.Select(c => c.Id + c.Title).SequenceEqual(Accounts.Select(a => a.Account.Id + a.Account.Title)))
        {
            Accounts.Clear();
            var copies = choices.Select(c => c.Title).Distinct().Count() > 1;
            foreach (var c in choices)
            {
                var label = copies && c.Region is { Length: > 0 } r ? $"{c.Name} \u2013 GTA VI ({r})" : c.Name;
                Accounts.Add(new AccountChoice(c, label, _shell.Command(async () => await _shell.Client.ChooseAccountAsync(c))));
            }
        }
        var step = ReadyToUpload || SendOpen ? 4 : HasSession ? 3 : Paired && SignedIn ? 2 : 1;
        StepItem.Advance(Steps, step);
        if (SendOpen && !ReadyToUpload && !Busy)
        {
            _sendOpen = false;     // sent, or every edit undone
            _understood = false;
            _deleted = false;
        }
        OnAllPropertiesChanged();
    }

    private async Task CheckSafelyAsync()
    {
        try
        {
            await CheckAsync(force: false);
        }
        catch (Exception e) when (e is EngineException or HttpRequestException or TaskCanceledException)
        {
            // The next poll tries again; Check again shows the error.
        }
    }

    private async Task SearchAsync()
    {
        Found.Clear();
        var answer = await _shell.Client.DiscoverPs5Async();
        if (answer?["consoles"] is System.Text.Json.Nodes.JsonArray consoles)
        {
            foreach (var c in consoles.OfType<System.Text.Json.Nodes.JsonObject>())
            {
                var host = EngineState.ReadString(c["host"]);
                if (host is not null)
                {
                    Found.Add(new FoundConsole(EngineState.ReadString(c["name"]) ?? "PS5", host,
                        _shell.Command(() => UseHostAsync(host), () => !Busy)));
                }
            }
        }
        _searched = true;
        OnPropertyChanged(nameof(NothingFound));
    }

    private async Task UseHostAsync(string host)
    {
        await _shell.Client.SelectConsoleAsync(host);
        await _shell.RefreshAsync();
        _shell.Show($"Using the PS5 at {host}.", MessageKind.Success);
    }

    private async Task UseLastAsync()
    {
        var answer = await _shell.Client.SelectLastConsoleAsync();
        if (answer?["found"]?.GetValue<bool>() == true)
        {
            await _shell.RefreshAsync();
            _shell.Show("Found the PS5 you used last time.", MessageKind.Success);
        }
        else
        {
            _shell.Show("The PS5 you used last time didn't answer. Check it's on and on the same network, then search again.", MessageKind.Warning);
        }
    }

    internal static bool IsValidHost(string text) =>
        IPAddress.TryParse(text, out var ip)
            ? ip.AddressFamily is System.Net.Sockets.AddressFamily.InterNetwork or System.Net.Sockets.AddressFamily.InterNetworkV6
            : Uri.CheckHostName(text) == UriHostNameType.Dns && text.Length <= 253;
}

public sealed record AccountChoice(Ps5Account Account, string Label, ICommand ChooseCommand);

public sealed record FoundConsole(string Name, string Host, ICommand UseCommand);
