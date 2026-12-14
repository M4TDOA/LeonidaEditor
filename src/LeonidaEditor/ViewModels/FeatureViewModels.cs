using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows.Input;
using LeonidaEditor.Core.Engine;

namespace LeonidaEditor.ViewModels;

/// <summary>
/// An edit page for the current save: loads its data when the page is shown,
/// when another save is chosen and after every edit, and sends changes through
/// the shell so they're merged with every other edit to that save.
/// </summary>
public abstract class FeaturePageViewModel : ObservableObject
{
    private bool _loading;
    private string? _problem;
    private string? _loadedFor;
    private readonly SemaphoreSlim _reloadGate = new(1, 1);
    private bool _visible;

    protected FeaturePageViewModel(MainViewModel shell)
    {
        Shell = shell;
        Shell.CurrentSaveChanged += async (_, _) => await ReloadAsync(force: true);
        Shell.EditsApplied += async (_, _) => await ReloadAsync(force: true);
        Shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.Applying) or nameof(MainViewModel.State))
            {
                OnPropertyChanged(nameof(CanEdit));
            }
            else if (e.PropertyName is nameof(MainViewModel.Experimental))
            {
                OnPropertyChanged(nameof(Experimental));
                _loadedFor = null;          // read again: experimental options come and go
                _ = ReloadAsync(force: true);
            }
        };
    }

    public MainViewModel Shell { get; }

    public bool CanEdit => Shell.CanEdit && !Loading && Problem is null;

    public bool Loading
    {
        get => _loading;
        private set
        {
            if (SetProperty(ref _loading, value))
            {
                OnPropertyChanged(nameof(CanEdit));
            }
        }
    }

    /// <summary>Why this part can't be edited for this save, in plain words; null when it can.</summary>
    public string? Problem
    {
        get => _problem;
        protected set
        {
            if (SetProperty(ref _problem, value))
            {
                OnPropertyChanged(nameof(CanEdit));
            }
        }
    }

    public bool HasSave => Shell.HasCurrentSave;

    /// <summary>Settings → Experimental edits is on.</summary>
    public bool Experimental => Shell.Experimental;

    /// <summary>Edits already made to this save, waiting to be sent.</summary>
    protected JsonObject? Applied => Shell.CurrentSlot?.Applied;

    public async Task ShownAsync()
    {
        _visible = true;
        await ReloadAsync(force: false);
    }

    public void Hidden() => _visible = false;

    private async Task ReloadAsync(bool force)
    {
        OnPropertyChanged(nameof(HasSave));
        if (force)
        {
            // Bug fix: a reload asked for while the page was hidden used to be dropped, so after an edit or a save
            // switch the page showed the old values when opened again. Forget what was loaded; the next show reads.
            _loadedFor = null;
        }

        // One read at a time, in the order asked. Two overlapping reads (switching saves quickly, or an edit landing
        // while the page loads) could finish out of order and leave the older save's values on screen.
        await _reloadGate.WaitAsync();
        try
        {
            if (!_visible || !Shell.Ready || Shell.CurrentSlot is not { CanEdit: true } slot || _loadedFor == slot.File)
            {
                return;
            }

            Loading = true;
            try
            {
                Problem = null;
                await LoadAsync(Shell.Client, slot.File);
                _loadedFor = slot.File;
            }
            catch (Exception e) when (e is EngineException or HttpRequestException or TaskCanceledException
                                          or System.Text.Json.JsonException or InvalidOperationException
                                          or FormatException or KeyNotFoundException or InvalidCastException)
            {
                // The last five: an answer the page couldn't read (an engine update changed its shape). Said on the
                // page instead of crashing the app from an event handler.
                Problem = e is EngineException ee ? ee.Message : "Couldn't read this save from the engine. Try again.";
                Services.AppLog.Write($"{GetType().Name} load failed: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                Loading = false;
            }
        }
        finally
        {
            _reloadGate.Release();
        }
    }

    protected abstract Task LoadAsync(EngineClient client, string file);

    protected AsyncCommand Command(Func<Task> run, Func<bool>? canRun = null) =>
        new(run, Shell.ShowError, () => CanEdit && (canRun?.Invoke() ?? true));

    /// <summary>The ids a part of the applied edits already lists for a character, or null for "all".</summary>
    protected HashSet<string>? PendingIds(string part, string character)
    {
        var node = Applied?[part]?[character];
        if (node is JsonValue v && v.TryGetValue<string>(out var s) && s == "all")
        {
            return null;
        }
        return (node as JsonArray)?.Select(n => n?.ToString() ?? "").ToHashSet() ?? [];
    }

    protected static string Plural(int n, string one, string many) =>
        n.ToString(CultureInfo.CurrentCulture) + " " + (n == 1 ? one : many);
}

// ---------------------------------------------------------------- weapons

public sealed class WeaponsViewModel(MainViewModel shell) : FeaturePageViewModel(shell)
{
    public ObservableCollection<CharacterWeaponsRow> Characters { get; } = [];

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        var data = WeaponsReader.Read(await client.GetSlotDetailAsync(file));
        Characters.Clear();
        foreach (var c in data)
        {
            Characters.Add(new CharacterWeaponsRow(this, c, PendingIds("guns", c.Key), PendingIds("missingAmmo", c.Key), PendingIds("consumables", c.Key)));
        }
        if (Characters.Count == 0)
        {
            Problem = "This save doesn't show its weapons yet. Play a little further into the story, save, and download again.";
        }
    }

    internal Task AddGunsAsync(CharacterWeaponsRow c, IReadOnlyList<GunRow> guns) =>
        Shell.ApplyAsync(new JsonObject { ["guns"] = new JsonObject { [c.Key] = Ids(guns.Select(g => g.Id)) } },
            $"{Plural(guns.Count, "gun", "guns")} added for {c.Name}.");

    internal Task AddAmmoAsync(CharacterWeaponsRow c) =>
        Shell.ApplyAsync(new JsonObject { ["missingAmmo"] = new JsonObject { [c.Key] = "all" } },
            $"Every ammo type added for {c.Name}, at a full load.");

    internal Task FillConsumablesAsync(CharacterWeaponsRow c) =>
        Shell.ApplyAsync(new JsonObject { ["consumables"] = new JsonObject { [c.Key] = "all" } },
            $"{c.Name}'s pocket items filled.");

    private static JsonArray Ids(IEnumerable<string> ids) => new(ids.Select(i => (JsonNode)i).ToArray());
}

public sealed class CharacterWeaponsRow : ObservableObject
{
    public CharacterWeaponsRow(WeaponsViewModel page, CharacterWeapons data, HashSet<string>? gunsPending, HashSet<string>? ammoPending, HashSet<string>? consPending)
    {
        Key = data.Key;
        Name = data.Name;
        Problem = data.Problem is null ? null : ErrorText.Describe(data.Problem, null);
        Guns = data.Guns.Select(g => new GunRow(g, gunsPending is null || gunsPending.Contains(g.Id), this)).ToList();
        AmmoPending = ammoPending is null || data.MissingAmmo.Count == 0;
        AmmoText = data.MissingAmmo.Count == 0
            ? "Carries every ammo type already."
            : AmmoPending
                ? $"{data.MissingAmmo.Count} ammo types will be added when you send the save."
                : $"Doesn't carry {data.MissingAmmo.Count} ammo types yet: " + string.Join(", ", data.MissingAmmo.Take(4).Select(a => a.Label)) + (data.MissingAmmo.Count > 4 ? "…" : ".");
        var toFill = data.Consumables.Where(c => !c.IsFull).ToList();
        ConsumablesPending = consPending is null || toFill.Count == 0;
        ConsumablesText = toFill.Count == 0
            ? "Every pocket item is full."
            : ConsumablesPending
                ? "Pocket items will be filled when you send the save."
                : "Not full: " + string.Join(", ", toFill.Select(c => $"{c.Label} {c.Value}/{c.Max}")) + ".";

        AddSelectedCommand = new AsyncCommand(() => page.AddGunsAsync(this, Guns.Where(g => g.Selected && !g.Pending).ToList()),
            page.Shell.ShowError, () => page.CanEdit && Guns.Any(g => g.Selected && !g.Pending));
        SelectAllCommand = new RelayCommand(_ =>
        {
            var all = Guns.Where(g => !g.Pending).All(g => g.Selected);
            foreach (var g in Guns.Where(g => !g.Pending))
            {
                g.Selected = !all;
            }
        });
        AddAmmoCommand = new AsyncCommand(() => page.AddAmmoAsync(this), page.Shell.ShowError, () => page.CanEdit && !AmmoPending);
        FillConsumablesCommand = new AsyncCommand(() => page.FillConsumablesAsync(this), page.Shell.ShowError, () => page.CanEdit && !ConsumablesPending);
    }

    public string Key { get; }
    public string Name { get; }
    public string? Problem { get; }
    public IReadOnlyList<GunRow> Guns { get; }
    public bool HasGuns => Guns.Count > 0;
    public string GunsText => Guns.Count == 0
        ? "Has every gun the editor can add."
        : $"{Plural(Guns.Count(g => !g.Pending), "gun", "guns")} can be added. Guns arrive in the car's trunk or the weapon locker, as they do when you buy them.";
    public bool AmmoPending { get; }
    public string AmmoText { get; }
    public bool ConsumablesPending { get; }
    public string ConsumablesText { get; }
    public ICommand AddSelectedCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand AddAmmoCommand { get; }
    public ICommand FillConsumablesCommand { get; }

    private static string Plural(int n, string one, string many) => n.ToString(CultureInfo.CurrentCulture) + " " + (n == 1 ? one : many);
}

public sealed class GunRow(GunOffer gun, bool pending, CharacterWeaponsRow owner) : ObservableObject
{
    private bool _selected;

    public string Id { get; } = gun.Id;
    public string Label { get; } = gun.Label;
    public string Kind { get; } = gun.Kind;
    public bool Pending { get; } = pending;
    public string Status => Pending ? "Will be added" : Kind;
    public CharacterWeaponsRow Owner { get; } = owner;

    public bool Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }
}

// ---------------------------------------------------------------- garage

public sealed class GarageViewModel : FeaturePageViewModel
{
    private const string AllClasses = "All types";
    private GarageInfo? _info;
    private string _search = string.Empty;
    private string _class = AllClasses;
    private int _pendingAdds;

    public GarageViewModel(MainViewModel shell) : base(shell) { }

    public ObservableCollection<string> Classes { get; } = [AllClasses];
    public ObservableCollection<CarRow> Cars { get; } = [];
    public ObservableCollection<OwnedCarRow> Owned { get; } = [];

    public bool NoOwned => _info is not null && Owned.Count == 0;

    internal GarageInfo? Info => _info;

    public string Search
    {
        get => _search;
        set
        {
            if (SetProperty(ref _search, value))
            {
                Filter();
            }
        }
    }

    public string Class
    {
        get => _class;
        set
        {
            if (value is not null && SetProperty(ref _class, value))
            {
                Filter();
            }
        }
    }

    public int FreeSpots => Math.Max(0, (_info?.FreeSpots ?? 0) - _pendingAdds);

    public string SpotsText => _info is null
        ? ""
        : FreeSpots == 0
            ? "Every garage spot you own is taken. Sell a car in the game, or buy another garage, then download again."
            : $"{Plural(FreeSpots, "free garage spot", "free garage spots")} left. Each car goes into the first free one.";

    public string PendingText => _pendingAdds == 0 ? "" : $"{Plural(_pendingAdds, "car", "cars")} waiting to be sent.";

    public bool NoMatches => _info is not null && Cars.Count == 0;

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        _info = GarageReader.Read(await client.GetGarageAsync(file));
        _pendingAdds = (Applied?["garage"]?["add"] as JsonArray)?.Count ?? 0;
        if (_info.Problem is not null)
        {
            Problem = ErrorText.Describe(_info.Problem, null);
        }
        var keep = _class;
        Classes.Clear();
        Classes.Add(AllClasses);
        foreach (var c in AllCars().Select(c => c.Class).Distinct().Order(StringComparer.CurrentCultureIgnoreCase))
        {
            Classes.Add(c);
        }
        _class = Classes.Contains(keep) ? keep : AllClasses;
        OnPropertyChanged(nameof(Class));
        Filter();
        Owned.Clear();
        foreach (var car in _info.Owned)
        {
            Owned.Add(new OwnedCarRow(car, this));
        }
        OnPropertyChanged(nameof(NoOwned));
        RemovableGarages.Clear();
        var removing = (Applied?["garage"]?["properties"]?["remove"] as JsonArray)?.Select(EngineState.ReadString).ToHashSet() ?? [];
        foreach (var p in _info.Properties.Where(p => p.Removable))
        {
            RemovableGarages.Add(new PropertyRow(p, removing.Contains(p.Id), this));
        }
        OnPropertyChanged(nameof(ShowGarages));
        OnPropertyChanged(nameof(FreeSpots));
        OnPropertyChanged(nameof(SpotsText));
        OnPropertyChanged(nameof(PendingText));
    }

    private void Filter()
    {
        Cars.Clear();
        if (_info is null)
        {
            return;
        }
        var pending = (Applied?["garage"]?["add"] as JsonArray)?.Select(a => EngineState.ReadString(a?["model"])).ToList() ?? [];
        foreach (var car in AllCars().Where(c =>
                     (_class == AllClasses || c.Class == _class)
                     && (_search.Length == 0 || c.Label.Contains(_search, StringComparison.CurrentCultureIgnoreCase))))
        {
            Cars.Add(new CarRow(car, pending.Count(m => m == car.Model), this));
        }
        OnPropertyChanged(nameof(NoMatches));
    }

    /// <summary>Road cars and bikes, police vehicles, and with Experimental edits on, aircraft, boats and the rest.</summary>
    private IEnumerable<CarModel> AllCars() =>
        _info is null ? [] : _info.Cars.Concat(_info.Police).Concat(_info.Special).Where(c => Experimental || !c.Experimental);

    internal Task AddAsync(CarModel car)
    {
        var add = new JsonObject { ["model"] = car.Model };
        if (car.PoliceSpec)
        {
            add["policeSpec"] = true;
        }
        else if (car.Police)
        {
            add["police"] = true;
            if (car.Variant is { } variant)
            {
                add["variant"] = variant;
            }
        }
        var garage = new JsonObject { ["add"] = new JsonArray(add) };
        if (car.Experimental)
        {
            garage["experimental"] = true;
        }
        return AddCarAsync(new JsonObject { ["garage"] = garage }, car);
    }

    private Task AddCarAsync(JsonObject change, CarModel car) =>
        Shell.ApplyAsync(change,
            $"{car.Label} added to a free garage spot.");

    internal JsonNode? PendingFor(string list, string key) =>
        (Applied?["garage"]?[list] as JsonArray)?.FirstOrDefault(e => e is JsonValue v ? EngineState.ReadString(v) == key : EngineState.ReadString(e?["key"]) == key);

    internal Task SetPlateAsync(OwnedCar car, string plate) =>
        Shell.ApplyAsync(Garage("plates", new JsonObject { ["key"] = car.Key, ["from"] = car.Plate ?? "", ["to"] = plate }),
            $"{car.Label} gets the plate {plate}.");

    internal Task UpgradeAsync(OwnedCar car, IReadOnlyList<string> add) =>
        Shell.ApplyAsync(Garage("upgrades", new JsonObject { ["key"] = car.Key, ["add"] = new JsonArray([.. add.Select(a => JsonValue.Create(a))]) }),
            $"{car.Label}: {string.Join(", ", add.Select(a => _info?.Upgrades.FirstOrDefault(u => u.Id == a).Label ?? a))} fitted.");

    internal Task ServiceAsync(OwnedCar car)
    {
        var change = Garage("condition", new JsonObject { ["key"] = car.Key, ["repair"] = true, ["refuel"] = true, ["clean"] = true });
        change["garage"]!["experimental"] = true;
        return Shell.ApplyAsync(change, $"{car.Label} repaired, refuelled and cleaned.");
    }

    internal Task UntrackAsync(OwnedCar car) =>
        Shell.ApplyAsync(Garage("untrack", JsonValue.Create(car.Key)!), $"{car.Label} no longer has a tracker.");

    internal async Task RemoveAsync(OwnedCar car)
    {
        var answer = System.Windows.MessageBox.Show(
            $"Remove {car.Label} from this save?\n\nIt's gone from the game once you send the save back. Your original save stays backed up, so you can put it back from the Saves page.",
            "Remove vehicle", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.No);
        if (answer == System.Windows.MessageBoxResult.Yes)
        {
            await Shell.ApplyAsync(Garage("remove", JsonValue.Create(car.Key)!), $"{car.Label} removed from the save.");
        }
    }

    internal async Task ModShopAsync(OwnedCar car)
    {
        var slots = car.CanMod ? ModCatalogReader.Read(await Shell.Client.GetModCatalogueAsync(car.Model), car.Model) : [];
        var shop = new ModShopViewModel(car, slots, _info?.Finishes ?? [], PendingFor("mods", car.Key), PendingFor("finishes", car.Key));
        var window = new LeonidaEditor.Views.ModShopWindow { DataContext = shop, Owner = System.Windows.Application.Current.MainWindow };
        if (window.ShowDialog() == true && shop.BuildChange() is { } change)
        {
            await Shell.ApplyAsync(change, $"{car.Label}: mod shop changes saved.");
        }
    }

    internal Task RemovePropertyAsync(OwnedProperty property)
    {
        var answer = System.Windows.MessageBox.Show(
            $"Remove {property.Label} from this save?\n\nExperimental. Any vehicles parked there must be removed first. Your original save stays backed up.",
            "Remove garage", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning, System.Windows.MessageBoxResult.No);
        return answer != System.Windows.MessageBoxResult.Yes
            ? Task.CompletedTask
            : Shell.ApplyAsync(new JsonObject
            {
                ["garage"] = new JsonObject
                {
                    ["properties"] = new JsonObject { ["remove"] = new JsonArray(property.Id) },
                    ["experimental"] = true,
                },
            }, $"{property.Label} removed from the save.");
    }

    public ObservableCollection<PropertyRow> RemovableGarages { get; } = [];
    public bool ShowGarages => Experimental && RemovableGarages.Count > 0;

    private static JsonObject Garage(string list, JsonNode entry) =>
        new() { ["garage"] = new JsonObject { [list] = new JsonArray(entry) } };
}

public sealed class OwnedCarRow : ObservableObject
{
    private readonly OwnedCar _car;
    private readonly GarageViewModel _page;
    private string _plate;

    public OwnedCarRow(OwnedCar car, GarageViewModel page)
    {
        _car = car;
        _page = page;
        var plateEdit = page.PendingFor("plates", car.Key);
        PendingPlate = EngineState.ReadString(plateEdit?["to"]);
        _plate = PendingPlate ?? car.Plate ?? "";

        var upgradeEdit = page.PendingFor("upgrades", car.Key);
        var pendingUpgrades = (upgradeEdit?["add"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToList() ?? [];
        MissingUpgrades = (page.Info?.Upgrades ?? []).Where(u => !car.Fitted.Contains(u.Id) && !pendingUpgrades.Contains(u.Id)).ToList();
        ServicePending = page.PendingFor("condition", car.Key) is not null;
        UntrackPending = page.PendingFor("untrack", car.Key) is not null;
        RemovePending = page.PendingFor("remove", car.Key) is not null;

        SetPlateCommand = new AsyncCommand(() => page.SetPlateAsync(car, CleanPlate!), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending && CleanPlate is { } p && p != (PendingPlate ?? car.Plate));
        UpgradeCommand = new AsyncCommand(() => page.UpgradeAsync(car, MissingUpgrades.Select(u => u.Id).ToList()), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending && MissingUpgrades.Count > 0);
        ServiceCommand = new AsyncCommand(() => page.ServiceAsync(car), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending && !ServicePending);
        UntrackCommand = new AsyncCommand(() => page.UntrackAsync(car), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending && !UntrackPending);
        RemoveCommand = new AsyncCommand(() => page.RemoveAsync(car), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending);
        ModShopCommand = new AsyncCommand(() => page.ModShopAsync(car), page.Shell.ShowError,
            () => page.CanEdit && !RemovePending);
        ShowModShop = page.Experimental && (car.CanMod || car.CanPaint);
        ShowService = car.CanService && (car.NeedsService || ServicePending) && page.Experimental;
    }

    public ICommand ModShopCommand { get; }
    public bool ShowModShop { get; }

    public string Label => _car.Label;

    public string Detail => string.Join(", ", new[]
    {
        _car.Where,
        _car.Owner is { } o ? Character.NameOf(o) + "'s" : null,
        RemovePending ? "will be removed" : null,
    }.Where(s => !string.IsNullOrEmpty(s)));

    public string? PendingPlate { get; }

    public string Plate
    {
        get => _plate;
        set => SetProperty(ref _plate, value);
    }

    private string? CleanPlate => GarageReader.CleanPlate(_plate, _page.Info?.PlateChars ?? "", _page.Info?.PlateLength ?? 8);

    public bool ShowPlate => _car.CanPlate;
    public string PlateText => _car.Plate is null ? "" : PendingPlate is null ? $"Plate {_car.Plate}" : $"Plate {_car.Plate}, changing to {PendingPlate}";

    public IReadOnlyList<(string Id, string Label)> MissingUpgrades { get; }
    public bool ShowUpgrade => _car.CanUpgrade;
    public string UpgradeText => MissingUpgrades.Count == 0 ? "Fully upgraded" : "Add " + string.Join(", ", MissingUpgrades.Select(u => u.Label.ToLowerInvariant()));

    public bool ServicePending { get; }
    public bool ShowService { get; }
    public string ServiceText => ServicePending ? "Will be repaired, refuelled and cleaned" : "Damaged, dirty or low on fuel";

    public bool UntrackPending { get; }
    public bool ShowUntrack => _car.CanUntrack && _car.Tracked;
    public string UntrackText => UntrackPending ? "Tracker will be removed" : "Has a tracker";

    public bool RemovePending { get; }

    public string AccessibleName => $"{Label}, {Detail}";

    public ICommand SetPlateCommand { get; }
    public ICommand UpgradeCommand { get; }
    public ICommand ServiceCommand { get; }
    public ICommand UntrackCommand { get; }
    public ICommand RemoveCommand { get; }
}

public sealed class PropertyRow(OwnedProperty property, bool pending, GarageViewModel page)
{
    public string Label { get; } = property.Label;
    public string Status { get; } = pending ? "Will be removed" : "";
    public ICommand RemoveCommand { get; } = new AsyncCommand(() => page.RemovePropertyAsync(property), page.Shell.ShowError, () => page.CanEdit && !pending);
}

public sealed class CarRow
{
    public CarRow(CarModel car, int pending, GarageViewModel page)
    {
        Label = car.Label;
        Class = (car.Police ? "Police look" : car.PoliceSpec ? "Unmarked police" : car.Class) + (car.Experimental ? " \u00b7 experimental" : "");
        Status = pending > 0 ? (pending == 1 ? "Will be added" : $"{pending} will be added") : car.Owned ? "You own one" : "";
        AddCommand = new AsyncCommand(() => page.AddAsync(car), page.Shell.ShowError, () => page.CanEdit && page.FreeSpots > 0);
        AccessibleName = $"Add {car.Label}, {car.Class}";
        Experimental = car.Experimental;
    }

    public string Label { get; }
    public string Class { get; }
    public string Status { get; }
    public bool Experimental { get; }
    public string AccessibleName { get; }
    public ICommand AddCommand { get; }
}

// ---------------------------------------------------------------- teleport

public sealed class TeleportViewModel : FeaturePageViewModel
{
    private const string AllAreas = "All areas";
    private TeleportInfo? _info;
    private string _area = AllAreas;

    public TeleportViewModel(MainViewModel shell) : base(shell) { }

    public ObservableCollection<string> Areas { get; } = [AllAreas];
    public ObservableCollection<SpotRow> Spots { get; } = [];

    public string Area
    {
        get => _area;
        set
        {
            if (value is not null && SetProperty(ref _area, value))
            {
                Filter();
            }
        }
    }

    public string WhereText
    {
        get
        {
            if (_info is null)
            {
                return "";
            }
            var who = _info.Character is { } c ? Character.NameOf(c) : "The player";
            var pending = PendingSpot();
            if (pending is not null)
            {
                return $"{who} will load in at {pending.Label}, {pending.Area}, once you send the save.";
            }
            return _info.Nearest is { } n ? $"{who} loads in near {n}, {_info.Area}." : $"{who} loads in around {_info.Area}.";
        }
    }

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        _info = TeleportReader.Read(await client.GetWorldAsync(file));
        if (_info.Problem is not null)
        {
            Problem = _info.Problem switch
            {
                "teleport_no_player" or "teleport_character" => "This save doesn't say where the player is, so it can't be moved. Save again in the game somewhere else and download again.",
                _ => ErrorText.Describe(_info.Problem, null),
            };
        }
        var keep = _area;
        Areas.Clear();
        Areas.Add(AllAreas);
        foreach (var a in _info.Areas)
        {
            Areas.Add(a);
        }
        _area = Areas.Contains(keep) ? keep : AllAreas;
        OnPropertyChanged(nameof(Area));
        Filter();
        OnPropertyChanged(nameof(WhereText));
    }

    private TeleportSpot? PendingSpot()
    {
        var id = EngineState.ReadString(Applied?["world"]?["teleport"]?["spot"]);
        return id is null ? null : _info?.Spots.FirstOrDefault(s => s.Id == id);
    }

    private void Filter()
    {
        Spots.Clear();
        if (_info is null)
        {
            return;
        }
        var pending = PendingSpot()?.Id;
        foreach (var s in _info.Spots.Where(s => _area == AllAreas || s.Area == _area))
        {
            Spots.Add(new SpotRow(s, s.Id == pending, this));
        }
    }

    internal Task GoAsync(TeleportSpot spot) =>
        Shell.ApplyAsync(new JsonObject { ["world"] = new JsonObject { ["teleport"] = new JsonObject { ["spot"] = spot.Id } } },
            $"You'll load in at {spot.Label}, {spot.Area}.");
}

public sealed class SpotRow(TeleportSpot spot, bool pending, TeleportViewModel page)
{
    public string Label { get; } = spot.Label;
    public string Detail { get; } = spot.Area + (spot.IsSaveSpot ? ", a place the game itself saved you" : "");
    public string Status { get; } = pending ? "Chosen" : "";
    public string AccessibleName { get; } = $"Load in at {spot.Label}, {spot.Area}";
    public ICommand GoCommand { get; } = new AsyncCommand(() => page.GoAsync(spot), page.Shell.ShowError, () => page.CanEdit && !pending);
}

// ---------------------------------------------------------------- player

public sealed class PlayerViewModel : FeaturePageViewModel
{
    private JsonNode? _world;
    private PlayerInfo? _info;
    private int _hour = 12;
    private int _minute;

    public PlayerViewModel(MainViewModel shell) : base(shell)
    {
        SetTimeCommand = Command(() => Shell.ApplyAsync(Change(w => w["time"] = new JsonObject { ["hour"] = Hour, ["minute"] = Minute }),
            $"Time of day set to {Hour:00}:{Minute:00}."));
        HealthCommand = Command(() => Shell.ApplyAsync(Change(w => w["health"] = 250), "Health filled."),
            () => _info?.Health < 250);
        SkillsCommand = Command(() => Shell.ApplyAsync(Change(w =>
        {
            w["lucia"] = new JsonObject { ["meter"] = "full", ["skills"] = 99 };
            w["jason"] = new JsonObject { ["meter"] = "full", ["skills"] = 99 };
        }), "Skills and special meters maxed for Lucia and Jason."), () => !SkillsDone);
        VestCommand = Command(() => Shell.ApplyAsync(Change(w =>
        {
            foreach (var c in _info?.Characters.Where(c => c.VestState == "can_add") ?? [])
            {
                w[c.Key] = new JsonObject { ["vest"] = true };
            }
        }), "Body armour added. Put the vest on at a wardrobe in the game to see it."), () => _info?.Characters.Any(c => c.VestState == "can_add") == true);
        FitnessCommand = Command(() => Shell.ApplyAsync(Change(w =>
        {
            w["levels"] = LevelTops();
            w["growth"] = new JsonObject
            {
                ["lucia"] = Capacities(),
                ["jason"] = Capacities(),
            };
        }), "Strength, cardio, focus and health, stamina and focus bars maxed."), () => _info?.Characters.Any(c => !c.LevelsMaxed || !c.CapacitiesMaxed) == true);
        MapCommand = Command(() => Shell.ApplyAsync(Change(w => w["fog"] = "known"), "Whole map revealed."), () => _info?.MapMissing > 0);
        RadioCommand = Command(() => Shell.ApplyAsync(Change(w => w["radio"] = new JsonObject { ["unlock"] = "music", ["vault"] = true }),
            "Every radio station unlocked."), () => _info is { } i && (i.RadioLocked > 0 || i.VaultLocked));
        ContactsCommand = Command(() => Shell.ApplyAsync(Change(w => w["contacts"] = PhoneReader.AllContacts(_world)),
            "Every contact added to the phones."), () => _phone?.ContactsMissing > 0 && Applied?["world"]?["contacts"] is null);
        NewsCommand = Command(() => Shell.ApplyAsync(Change(w => w["news"] = new JsonObject { ["read"] = "all" }),
            "Every news story marked as read."), () => _phone is { NewsUnread: > 0, CanMarkNewsRead: true } && Applied?["world"]?["news"] is null);
    }

    private PhoneInfo? _phone;

    public ICommand ContactsCommand { get; }
    public ICommand NewsCommand { get; }

    public string ContactsText => _phone is null ? "" : _phone.ContactsMissing == 0
        ? "Every contact is on the phones."
        : $"{_phone.ContactsMissing} contacts can still be added to Lucia's and Jason's phones." + Pending("contacts");

    public string NewsText => _phone is null ? "" : _phone.NewsUnread == 0
        ? "No unread news."
        : $"{_phone.NewsUnread} unread stories in the news app." + Pending("news");

    public IReadOnlyList<int> Hours { get; } = Enumerable.Range(0, 24).ToList();
    public IReadOnlyList<int> Minutes { get; } = [0, 15, 30, 45];

    public int Hour { get => _hour; set => SetProperty(ref _hour, value); }
    public int Minute { get => _minute; set => SetProperty(ref _minute, value); }

    public ICommand SetTimeCommand { get; }
    public ICommand HealthCommand { get; }
    public ICommand SkillsCommand { get; }
    public ICommand VestCommand { get; }
    public ICommand FitnessCommand { get; }
    public ICommand MapCommand { get; }
    public ICommand RadioCommand { get; }

    public string TimeText => _info?.Hour is { } h ? $"Now {h:00}:{_info.Minute ?? 0:00}" + Pending("time") : "";
    public string HealthText => _info?.Health is { } h ? $"{h:0} of {_info.HealthMax ?? 250:0}" + Pending("health") : "";
    public bool SkillsDone => _info?.Characters.All(c => c.SkillsLowest >= 99 && c.Meter >= 100) ?? false;
    public string SkillsText => _info is null ? "" : string.Join(", ", _info.Characters.Select(c => $"{c.Name}: skills {c.SkillsLowest}+, meter {c.Meter}")) + Pending("lucia");
    public string VestText => _info is null ? "" : string.Join(", ", _info.Characters.Select(c => $"{c.Name}: " + c.VestState switch
    {
        "worn" => "wearing armour",
        "stored" => "armour stored",
        "can_add" => "no armour yet",
        "no_vest" => "doesn't own a vest",
        _ => "unknown",
    }));
    public string FitnessText => _info is null ? "" : _info.Characters.All(c => c.LevelsMaxed && c.CapacitiesMaxed) ? "Already at the top for both." : "Not at the top yet." + Pending("levels");
    public string MapText => _info is null ? "" : _info.MapMissing == 0 ? "The whole map is revealed." : $"{_info.MapMissing} of {_info.MapTotal} map areas still hidden." + Pending("fog");
    public string RadioText => _info is null ? "" : _info.RadioLocked == 0 && !_info.VaultLocked ? "Every station is unlocked." : "Some stations are still locked." + Pending("radio");

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        _world = await client.GetWorldAsync(file);
        _info = PlayerReader.Read(_world);
        _phone = PhoneReader.Read(_world);
        if (_info.Hour is { } h)
        {
            Hour = h;
            Minute = Minutes.OrderBy(m => Math.Abs(m - (_info.Minute ?? 0))).First();
        }
        OnAllPropertiesChanged();
    }

    private string Pending(string key) => Applied?["world"]?[key] is null ? "" : " (changed, waiting to be sent)";

    private static JsonObject Change(Action<JsonObject> fill)
    {
        var world = new JsonObject();
        fill(world);
        return new JsonObject { ["world"] = world };
    }

    private static JsonObject Capacities() => new()
    {
        ["healthmax"] = 100, ["staminamax"] = 100, ["meleestaminamax"] = 100, ["specialabilitymax"] = 100,
    };

    /// <summary>Each level at the top the engine writes for that character (Jason's strength stops at 3).</summary>
    private JsonObject LevelTops()
    {
        var tops = new JsonObject();
        foreach (var c in (_world?["levels"]?["characters"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var levels = new JsonObject();
            foreach (var (name, level) in (c["levels"] as JsonObject) ?? [])
            {
                if (EngineState.ReadInt(level?["max"]) is { } max)
                {
                    levels[name] = max;
                }
            }
            if (EngineState.ReadString(c["key"]) is { } key && levels.Count > 0)
            {
                tops[key] = levels;
            }
        }
        return tops;
    }
}

// ---------------------------------------------------------------- cheats

public sealed class CheatsViewModel : FeaturePageViewModel
{
    private CheatsInfo? _info;

    public CheatsViewModel(MainViewModel shell) : base(shell)
    {
        UnlockAllCommand = Command(() => Shell.ApplyAsync(CheatsChange("all", storyFlag: null), "Every cheat unlocked."),
            () => Cheats.Any(c => !c.Done));
        StoryFlagCommand = Command(() => Shell.ApplyAsync(CheatsChange(new JsonArray(), storyFlag: true),
            "Cheats can now be used before the story ends."), () => !StoryFlagDone);
    }

    public ObservableCollection<CheatRow> Cheats { get; } = [];
    public ICommand UnlockAllCommand { get; }
    public ICommand StoryFlagCommand { get; }

    public string Summary => _info is null ? "" : $"{Cheats.Count(c => c.Done)} of {_info.Total} unlocked or waiting to be sent.";

    public bool StoryFlagDone => (_info?.StoryFlagSet ?? false) || EngineState.ReadBool(Applied?["completion"]?["cheats"]?["story_flag"]) == true;

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        _info = CompletionReader.ReadCheats(await client.GetCompletionAsync(file));
        if (_info.Problem is not null)
        {
            Problem = ErrorText.Describe(_info.Problem, null);
        }
        var pendingNode = Applied?["completion"]?["cheats"]?["cheats"];
        var all = pendingNode is JsonValue v && v.TryGetValue<string>(out var s) && s == "all";
        var pending = (pendingNode as JsonArray)?.Select(n => n?.ToString()).ToHashSet() ?? [];
        Cheats.Clear();
        foreach (var c in _info.Cheats)
        {
            Cheats.Add(new CheatRow(c, !c.Unlocked && (all || pending.Contains(c.Id)), this));
        }
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(StoryFlagDone));
    }

    internal Task UnlockAsync(CheatInfo cheat) =>
        Shell.ApplyAsync(CheatsChange(new JsonArray(cheat.Id), storyFlag: null), $"{cheat.Name} unlocked.");

    private static JsonObject CheatsChange(JsonNode cheats, bool? storyFlag)
    {
        var part = new JsonObject { ["cheats"] = cheats };
        if (storyFlag is { } flag)
        {
            part["story_flag"] = flag;
        }
        return new JsonObject { ["completion"] = new JsonObject { ["cheats"] = part } };
    }
}

public sealed class CheatRow(CheatInfo cheat, bool pending, CheatsViewModel page)
{
    public string Name { get; } = cheat.Name;
    public string Effect { get; } = cheat.Effect;
    public string Condition { get; } = "Normally unlocked by: " + cheat.Condition;
    public string Buttons { get; } = cheat.ButtonText;
    public string ButtonsSpoken { get; } = "Button code: " + cheat.ButtonWords;
    public bool Done { get; } = cheat.Unlocked || pending;
    public string Status { get; } = cheat.Unlocked ? "Unlocked" : pending ? "Will be unlocked" : "";
    public ICommand UnlockCommand { get; } = new AsyncCommand(() => page.UnlockAsync(cheat), page.Shell.ShowError, () => page.CanEdit && !(cheat.Unlocked || pending));
}

// ---------------------------------------------------------------- progress

public sealed class ProgressViewModel : FeaturePageViewModel
{
    private double? _overall;
    private JsonNode? _completion;
    private JsonObject? _everything;
    private int _everythingLines;
    private IReadOnlySet<string> _improved = new HashSet<string>();

    public ProgressViewModel(MainViewModel shell) : base(shell)
    {
        CompleteAllCommand = Command(() => Shell.ApplyAsync(_everything!,
            _everythingLines == 0 ? "Map discoveries and gym memberships completed." : $"{_everythingLines} checklist parts completed."), () => _everything is not null);
    }

    public ObservableCollection<ProgressRow> Lines { get; } = [];

    public ICommand CompleteAllCommand { get; }

    public string CompleteAllText => _everything is null
        ? "Everything that can be completed from here is done. The rest has to be played."
        : _everythingLines == 0
            ? "Fills in the map discoveries and gym memberships still open. Story missions, optional tasks and gang clears have to be played."
            : $"Completes {_everythingLines} parts of the checklist at once, plus any map discoveries and gym memberships still open. Story missions, optional tasks and gang clears have to be played.";

    internal Task CompleteLineAsync(ChecklistLine line) =>
        CompletionPlanner.ForLine(_completion, line.Key) is { } edit
            ? Shell.ApplyAsync(edit, $"{line.Label} completed.")
            : Task.CompletedTask;

    internal bool CanCompleteLine(ChecklistLine line) =>
        CanEdit && _improved.Contains(line.Key) && CompletionPlanner.CanComplete(_completion, line.Key, line.Done) && !Pending(line.Key);

    /// <summary>Whether this line's edit is already among the changes waiting to be sent.</summary>
    private bool Pending(string key)
    {
        if (Applied?["completion"] is not JsonObject applied || CompletionPlanner.ForLine(_completion, key)?["completion"] is not JsonObject want)
        {
            return false;
        }
        foreach (var (part, value) in want)
        {
            if (applied[part] is not JsonObject have)
            {
                return false;
            }
            foreach (var list in new[] { "lines", "categories", "groups" })
            {
                if (value?[list] is JsonArray needed
                    && !needed.All(v => have[list] is JsonArray got && got.Any(x => JsonNode.DeepEquals(x, v))))
                {
                    return false;
                }
            }
        }
        return true;
    }

    public string OverallText => _overall is { } o ? o.ToString("0.#", CultureInfo.CurrentCulture) + "%" : "";

    public double OverallValue => _overall ?? 0;

    public string DoneText => Lines.Count == 0 ? "" : $"{Lines.Count(l => l.Line.Done)} of {Lines.Count} parts complete. Figures are from the save as it was downloaded.";

    protected override async Task LoadAsync(EngineClient client, string file)
    {
        _completion = await client.GetCompletionAsync(file);
        var info = CompletionReader.ReadProgress(_completion);
        _overall = info.Overall;
        // The engine's preview shows which lines an edit really moves; lines this save can't take yet stay off.
        _improved = CompletionPlanner.Candidates(_completion).Any()
            ? CompletionPlanner.Improved(_completion, await client.PreviewAsync(CompletionPlanner.PreviewBody(_completion, file)))
            : new HashSet<string>();
        _everything = CompletionPlanner.Everything(_completion, out _everythingLines, _improved);
        if (_everything is not null && Applied?["completion"] is JsonObject applied
            && _everything["completion"] is JsonObject want && want.All(p => applied[p.Key] is not null))
        {
            _everything = null;     // already picked; it shows under Changes waiting to be sent
        }
        Lines.Clear();
        foreach (var line in info.Lines.OrderBy(l => l.Done).ThenBy(l => l.Percent))
        {
            Lines.Add(new ProgressRow(line, this));
        }
        OnPropertyChanged(nameof(CompleteAllText));
        if (info.Problem is not null && Lines.Count == 0)
        {
            Problem = ErrorText.Describe(info.Problem, null);
        }
        OnPropertyChanged(nameof(OverallText));
        OnPropertyChanged(nameof(OverallValue));
        OnPropertyChanged(nameof(DoneText));
    }
}

public sealed class ProgressRow
{
    public ProgressRow(ChecklistLine line, ProgressViewModel page)
    {
        Line = line;
        CanComplete = page.CanCompleteLine(line);
        CompleteCommand = new AsyncCommand(() => page.CompleteLineAsync(line), page.Shell.ShowError, () => page.CanCompleteLine(line));
    }

    public ChecklistLine Line { get; }
    public string Label => Line.Label;
    public string Section => Line.Section;
    public double Percent => Line.Percent;
    public string ValueText => Line.ValueText;
    public bool Done => Line.Done;
    public bool CanComplete { get; }
    public ICommand CompleteCommand { get; }
}
