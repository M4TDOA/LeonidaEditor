using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using LeonidaEditor.Core;
using LeonidaEditor.Core.Engine;
using LeonidaEditor.Services;

namespace LeonidaEditor.ViewModels;

public enum Page
{
    Home,
    Ps5,
    Xbox,
    Saves,
    Weapons,
    Garage,
    Teleport,
    Player,
    Cheats,
    Progress,
    Settings,
}

public sealed record NavEntry(Page Page, string Glyph, string Label);

/// <summary>One save in the picker at the top of the edit pages.</summary>
public sealed record SaveChoice(string File, string Title);

public enum MessageKind
{
    Info,
    Success,
    Warning,
    Error,
}

public sealed class MainViewModel : ObservableObject, IAsyncDisposable
{
    private readonly DispatcherTimer _poll;
    private bool _polling;
    private EngineState? _state;
    private NavEntry _selected;
    private string? _message;
    private MessageKind _messageKind;
    private string _engineStatus = "Starting the engine";
    private bool _ready;
    private string? _startError;

    public MainViewModel()
    {
        Session = new EngineSession();
        Session.EngineExited += (_, code) => App.Current.Dispatcher.BeginInvoke(() => OnEngineExited(code));

        Nav =
        [
            new(Page.Home, "", "Home"),
            new(Page.Ps5, "", "PS5"),
            new(Page.Xbox, "", "Xbox"),
            new(Page.Saves, "\uE74E", "Saves"),
            new(Page.Weapons, "\uE945", "Weapons"),
            new(Page.Garage, "\uE804", "Garage"),
            new(Page.Teleport, "\uE707", "Teleport"),
            new(Page.Player, "\uE77B", "Player"),
            new(Page.Cheats, "\uE785", "Cheats"),
            new(Page.Progress, "\uE7C1", "Progress"),
            new(Page.Settings, "\uE713", "Settings"),
        ];
        _selected = Nav[0];

        Ps5 = new Ps5ViewModel(this);
        Xbox = new XboxViewModel(this);
        Saves = new SavesViewModel(this);
        Settings = new SettingsViewModel(this);
        Weapons = new WeaponsViewModel(this);
        Garage = new GarageViewModel(this);
        Teleport = new TeleportViewModel(this);
        Player = new PlayerViewModel(this);
        Cheats = new CheatsViewModel(this);
        Progress = new ProgressViewModel(this);

        CancelJobCommand = Command(() => Client.CancelAsync(), () => JobVisible);
        DismissMessageCommand = new RelayCommand(_ => Message = null);
        RetryStartCommand = new AsyncCommand(StartAsync, ShowError, () => !Ready && StartError is not null);
        GoCommand = new RelayCommand(p =>
        {
            if (p is Page page)
            {
                Navigate(page);
            }
            else if (p is string s && Enum.TryParse<Page>(s, out var named))
            {
                Navigate(named);
            }
        });

        _poll = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _poll.Tick += async (_, _) => await PollAsync();
        // Ask again at once when the window comes back to the front, instead of waiting for the next tick.
        Application.Current.Activated += async (_, _) => await PollAsync();
    }

    public EngineSession Session { get; }

    public IReadOnlyList<NavEntry> Nav { get; }

    public Ps5ViewModel Ps5 { get; }
    public XboxViewModel Xbox { get; }
    public SavesViewModel Saves { get; }
    public SettingsViewModel Settings { get; }
    public WeaponsViewModel Weapons { get; }
    public GarageViewModel Garage { get; }
    public TeleportViewModel Teleport { get; }
    public PlayerViewModel Player { get; }
    public CheatsViewModel Cheats { get; }
    public ProgressViewModel Progress { get; }

    // ---- The save every edit page works on

    /// <summary>The saves that can be edited, for the picker at the top of each edit page.</summary>
    public ObservableCollection<SaveChoice> SaveChoices { get; } = [];

    private SaveChoice? _currentSave;
    private string _saveSignature = string.Empty;
    private bool _applying;

    public SaveChoice? CurrentSave
    {
        get => _currentSave;
        set
        {
            if (value is not null && SetProperty(ref _currentSave, value))
            {
                OnPropertyChanged(nameof(CurrentSlot));
                OnPropertyChanged(nameof(HasCurrentSave));
                CurrentSaveChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public SaveSlot? CurrentSlot
    {
        get
        {
            // Asked for by every button's "can I run?" check: found once per state and save, not every time.
            if (!ReferenceEquals(_slotFor, State) || _slotFile != _currentSave?.File)
            {
                _slotFor = State;
                _slotFile = _currentSave?.File;
                _slot = State?.Slots.FirstOrDefault(s => s.File == _slotFile);
            }
            return _slot;
        }
    }

    private EngineState? _slotFor;
    private string? _slotFile;
    private SaveSlot? _slot;

    public bool HasCurrentSave => CurrentSlot is { CanEdit: true };

    /// <summary>True while an edit is being written, so pages disable their buttons.</summary>
    public bool Applying
    {
        get => _applying;
        private set
        {
            if (SetProperty(ref _applying, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool CanEdit => Ready && !Applying && !(State?.JobRunning ?? false) && HasCurrentSave;

    /// <summary>Raised when another save is chosen, and after an edit is saved, so pages reload.</summary>
    public event EventHandler? CurrentSaveChanged;

    public event EventHandler? EditsApplied;

    /// <summary>
    /// Saves a change to the current save: merged with every edit already
    /// applied (the engine rebuilds the save from the original each time),
    /// sent, and followed until the engine has written it.
    /// </summary>
    public async Task<bool> ApplyAsync(JsonObject change, string doneMessage)
    {
        if (CurrentSlot is not { } slot || State is not { } state)
        {
            Show("Download your saves first, then choose one at the top of the page.", MessageKind.Warning);
            return false;
        }

        Applying = true;
        try
        {
            if (slot.IsAutosave && change["garage"] is JsonObject garage)
            {
                garage["autosave"] = true;     // keeps the Autosave within the game's size limit
            }
            var job = await Client.ApplyEditsAsync(slot.File, state.SelectionId, slot.Applied, change);
            var end = await Client.WaitForJobAsync(job, TimeSpan.FromMinutes(3));
            await PollAsync();
            if (end is not null && EngineState.JobFailed(end))
            {
                var code = end.ErrorCode ?? "failed";
                Show(ErrorText.Describe(code.StartsWith("save_", StringComparison.Ordinal) ? code[5..] : code, end.ErrorDetail), MessageKind.Error);
                return false;
            }
            Show(doneMessage + " Send it back from the PS5 or Xbox page when you're ready.", MessageKind.Success);
            EditsApplied?.Invoke(this, EventArgs.Empty);
            return true;
        }
        finally
        {
            Applying = false;
        }
    }

    private void UpdateSaveChoices(EngineState state)
    {
        var editable = state.Slots.Where(s => s.CanEdit).ToList();
        var signature = string.Join("|", editable.Select(s => s.File + "/" + s.Subtitle));
        if (signature == _saveSignature)
        {
            OnPropertyChanged(nameof(CurrentSlot));
            OnPropertyChanged(nameof(HasCurrentSave));
            return;
        }
        _saveSignature = signature;
        var keep = _currentSave?.File;
        SaveChoices.Clear();
        foreach (var s in editable)
        {
            SaveChoices.Add(new SaveChoice(s.File, s.Subtitle.Length > 0 ? s.Subtitle : s.IsAutosave ? "Autosave" : s.File));
        }
        var next = SaveChoices.FirstOrDefault(c => c.File == keep) ?? SaveChoices.FirstOrDefault();
        if (next is null)
        {
            _currentSave = null;
            OnPropertyChanged(nameof(CurrentSave));
            OnPropertyChanged(nameof(CurrentSlot));
            OnPropertyChanged(nameof(HasCurrentSave));
            return;
        }
        if (next != _currentSave)
        {
            CurrentSave = next;
        }
        else
        {
            CurrentSaveChanged?.Invoke(this, EventArgs.Empty);   // same file, new download: reload
        }
    }

    public ICommand CancelJobCommand { get; }
    public ICommand DismissMessageCommand { get; }
    public ICommand RetryStartCommand { get; }
    public ICommand GoCommand { get; }

    public EngineClient Client => Session.Client ?? throw new InvalidOperationException("The engine isn't running.");

    public EngineState? State
    {
        get => _state;
        private set
        {
            _state = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(JobVisible));
            OnPropertyChanged(nameof(JobTitle));
            OnPropertyChanged(nameof(JobStage));
            OnPropertyChanged(nameof(JobFraction));
            OnPropertyChanged(nameof(JobIndeterminate));
            OnPropertyChanged(nameof(PlatformSummaryPs5));
            OnPropertyChanged(nameof(PlatformSummaryXbox));
            OnPropertyChanged(nameof(EngineVersion));
        }
    }

    public NavEntry SelectedNav
    {
        get => _selected;
        set
        {
            if (value is not null && SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(CurrentPage));
            }
        }
    }

    public Page CurrentPage => _selected.Page;

    public bool Ready
    {
        get => _ready;
        private set => SetProperty(ref _ready, value);
    }

    public string? StartError
    {
        get => _startError;
        private set => SetProperty(ref _startError, value);
    }

    public string EngineStatus
    {
        get => _engineStatus;
        private set => SetProperty(ref _engineStatus, value);
    }

    public string EngineVersion => State?.Version ?? "";

    public string AppVersion => EngineSession.AppVersion;

    private bool _experimental = LeonidaEditor.Core.AppSettings.Load().Experimental;
    private AvailableUpdate? _update;

    /// <summary>A newer published release, found by the start-up check (Settings → Check for updates).</summary>
    public AvailableUpdate? Update
    {
        get => _update;
        private set => SetProperty(ref _update, value);
    }

    /// <summary>One request to GitHub's public API; silent when offline or when nothing is newer.</summary>
    private async Task CheckForUpdateAsync()
    {
        if (!LeonidaEditor.Core.AppSettings.Load().CheckForUpdates)
        {
            return;
        }
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LeonidaEditor/" + EngineSession.AppVersion.Split('+')[0]);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            var json = System.Text.Json.Nodes.JsonNode.Parse(await http.GetStringAsync(UpdateCheck.LatestUrl));
            Update = UpdateCheck.Newer(json, EngineSession.AppVersion);
            if (Update is { } u)
            {
                Show($"Leonida Editor {u.Version} is out. Get it from Settings.");
            }
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // offline or GitHub busy: try again next start
        }
    }

    /// <summary>Settings → Experimental edits: shows the edits the engine marks experimental.</summary>
    public bool Experimental
    {
        get => _experimental;
        set => SetProperty(ref _experimental, value);
    }

    // ---- Message bar
    public string? Message
    {
        get => _message;
        set => SetProperty(ref _message, value);
    }

    public MessageKind MessageKind
    {
        get => _messageKind;
        private set => SetProperty(ref _messageKind, value);
    }

    public void Show(string message, MessageKind kind = MessageKind.Info)
    {
        MessageKind = kind;
        Message = message;
    }

    public void ShowError(Exception e) => Show(e switch
    {
        EngineException ee => ee.Message,
        HttpRequestException => "Lost contact with the engine. Restart Leonida Editor if this keeps happening.",
        TaskCanceledException => "The engine took too long to answer. Try again.",
        _ => e.Message,
    }, MessageKind.Error);

    // ---- Running task (download, send back, ...)
    public bool JobVisible => State?.JobRunning ?? false;

    public string JobTitle => State?.Job?.Kind switch
    {
        "download" => "Downloading saves",
        "upload" => "Sending back to the PS5",
        "send-prep" => "Getting the save ready to send",
        "pair" => "Pairing with the PS5",
        "patch" or "patch-many" => "Saving your edits",
        "restore" => "Putting the original save back",
        { } k when k.StartsWith("xbox", StringComparison.Ordinal) => "Working with Xbox cloud storage",
        { Length: > 0 } k => char.ToUpperInvariant(k[0]) + k[1..].Replace('-', ' '),
        _ => "Working",
    };

    public string JobStage => ErrorText.Stage(State?.Job?.Stage);

    public double JobFraction => (State?.Job?.Fraction ?? 0) * 100;

    public bool JobIndeterminate => State?.Job?.Fraction is null;

    // ---- Home summaries
    public string PlatformSummaryPs5 => State switch
    {
        null => "",
        { HasSession: true } => "Saves downloaded and ready to edit",
        { Console: { } c, Paired: true } => $"Paired with {c.Name} at {c.Host}",
        { Console: { } c } => $"{c.Name} at {c.Host}, not paired yet",
        _ => "Not connected. Your PS5 sends saves over your home network.",
    };

    public string PlatformSummaryXbox => State?.Xbox switch
    {
        null => "",
        { Supported: false } => "Needs Windows with the Xbox app",
        { Batch: not null } x => $"{x.Saves.Count} saves downloaded for {x.Gamertag}",
        { Gamertag: { Length: > 0 } g } => $"Signed in as {g}",
        _ => "Not signed in. Uses the Xbox app's sign-in on this PC.",
    };

    public void Navigate(Page page) => SelectedNav = Nav.First(n => n.Page == page);

    public AsyncCommand Command(Func<Task> run, Func<bool>? canRun = null) =>
        new(run, ShowError, () => Ready && (canRun?.Invoke() ?? true));

    public async Task StartAsync()
    {
        StartError = null;
        EngineStatus = "Starting the engine";
        try
        {
            await Session.StartAsync();
            Ready = true;
            EngineStatus = "Engine running";
            _ = CheckForUpdateAsync();
            await PollAsync();
            _poll.Start();
        }
        catch (Exception e) when (e is EngineStartException or System.ComponentModel.Win32Exception or IOException
                                       or OperationCanceledException or HttpRequestException)
        {
            Ready = false;
            StartError = e.Message;
            EngineStatus = "Engine not running";
            await Session.DisposeAsync();
        }
    }

    /// <summary>Asks for the state now instead of waiting for the next tick.</summary>
    public Task RefreshAsync() => PollAsync();

    private async Task PollAsync()
    {
        if (_polling || Session.Client is null)
        {
            return;
        }
        _polling = true;
        try
        {
            var state = await Session.Client.GetStateAsync();
            // Most polls bring nothing new: then nothing on screen is touched, so clicks and typing never wait on it.
            var unchanged = state.Text is not null && state.Text == State?.Text;
            _poll.Interval = PollInterval(state);
            if (unchanged)
            {
                EngineStatus = "Engine running";
                return;
            }
            State = state;
            UpdateSaveChoices(state);
            Ps5.Refresh(state);
            Xbox.Refresh(state);
            Saves.Refresh(state);
            Settings.Refresh();
            EngineStatus = "Engine running";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or EngineException)
        {
            EngineStatus = "Engine not answering";
        }
        finally
        {
            _polling = false;
        }
    }

    /// <summary>Every second while something runs (a download, a send, an edit), every 3 s otherwise, and every
    /// 10 s while the window is in the background.</summary>
    private TimeSpan PollInterval(EngineState state) =>
        state.JobRunning || Applying ? TimeSpan.FromSeconds(1)
        : Application.Current?.MainWindow?.IsActive == false ? TimeSpan.FromSeconds(10)
        : TimeSpan.FromSeconds(3);

    private void OnEngineExited(int code)
    {
        _poll.Stop();
        if (!Ready)
        {
            return;
        }
        Ready = false;
        EngineStatus = "Engine stopped";
        StartError = $"The engine stopped unexpectedly (exit code {code}). Your saves and backups are kept. Select Try again to restart it.";
    }

    public async ValueTask DisposeAsync()
    {
        _poll.Stop();
        Ready = false;
        await Session.DisposeAsync();
    }
}
