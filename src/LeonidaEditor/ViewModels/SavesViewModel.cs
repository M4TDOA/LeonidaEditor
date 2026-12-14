using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text;
using System.Windows.Input;
using LeonidaEditor.Core.Engine;

namespace LeonidaEditor.ViewModels;

/// <summary>
/// The quick edits that live natively: money and ammo for one save at a time.
/// The other edit pages (Weapons, Garage, Teleport, Player, Cheats, Progress) each cover one part of the save.
/// </summary>
public sealed class SavesViewModel : ObservableObject
{
    private readonly MainViewModel _shell;
    private EngineState? _state;
    private string _signature = string.Empty;
    private SlotRow? _selected;

    public SavesViewModel(MainViewModel shell)
    {
        _shell = shell;
        SaveCommand = shell.Command(SaveAsync, () => !Busy && Selected is { HasChanges: true, IsValid: true });
        DiscardCommand = new RelayCommand(_ => Selected?.Reset(), () => Selected is { HasChanges: true });
        RestoreCommand = shell.Command(RestoreAsync, () => !Busy && Selected is { Modified: true });
    }

    public ObservableCollection<SlotRow> Slots { get; } = [];

    public ICommand SaveCommand { get; }
    public ICommand DiscardCommand { get; }
    public ICommand RestoreCommand { get; }

    public bool Busy => _state?.JobRunning ?? false;

    public bool HasSaves => Slots.Count > 0;

    public string NextStepText => _state switch
    {
        { XboxSessionOpen: true } => "Send your edits from the Xbox page when you're done.",
        { ReadyToUpload: true } => "Your edits are saved. Send them back from the PS5 page.",
        _ => "Change a value, then select Save edits. Nothing reaches your console until you send it back.",
    };

    public SlotRow? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value) && value is not null
                && _shell.SaveChoices.FirstOrDefault(c => c.File == value.File) is { } choice)
            {
                _shell.CurrentSave = choice;     // the other edit pages follow the save chosen here
            }
        }
    }

    public void Refresh(EngineState state)
    {
        _state = state;
        var slots = state.Slots;
        var signature = Signature(slots) + "#" + string.Join(";", slots.Select(x => x.Applied?.ToJsonString()));

        // Rebuild only when the save data changed, so typing isn't wiped every second.
        if (signature != _signature)
        {
            _signature = signature;
            var keep = Selected?.File ?? _shell.CurrentSave?.File;
            Slots.Clear();
            foreach (var slot in slots)
            {
                Slots.Add(new SlotRow(slot));
            }
            Selected = Slots.FirstOrDefault(s => s.File == keep) ?? Slots.FirstOrDefault();
        }

        OnPropertyChanged(nameof(Busy));
        OnPropertyChanged(nameof(HasSaves));
        OnPropertyChanged(nameof(NextStepText));
    }

    private async Task SaveAsync()
    {
        if (Selected is not { } slot)
        {
            return;
        }
        if (_shell.CurrentSave?.File != slot.File && _shell.SaveChoices.FirstOrDefault(c => c.File == slot.File) is { } choice)
        {
            _shell.CurrentSave = choice;
        }
        var money = slot.Money.Where(m => m.HasChange).Select(m => m.ToEdit()).ToList();
        var ammo = slot.Ammo.Where(a => a.HasChange).Select(a => a.ToEdit()).ToList();
        // Merged with every other edit to this save (cars, teleport, ...), so none of them is lost.
        await _shell.ApplyAsync(new JsonObject { ["money"] = ToArray(money), ["ammo"] = ToArray(ammo) },
            $"{money.Count + ammo.Count} change(s) saved to {slot.Title}. The original stays backed up.");
    }

    private async Task RestoreAsync()
    {
        if (Selected is not { } slot)
        {
            return;
        }
        var answer = System.Windows.MessageBox.Show(
            System.Windows.Application.Current.MainWindow,
            $"Undo every edit to {slot.Title} and put the original back?",
            "Undo all edits",
            System.Windows.MessageBoxButton.OKCancel,
            System.Windows.MessageBoxImage.Question,
            System.Windows.MessageBoxResult.Cancel);
        if (answer == System.Windows.MessageBoxResult.OK)
        {
            await _shell.Client.RestoreSlotAsync(slot.File, _state?.SelectionId);
        }
    }

    internal async Task RemoveGroupAsync(SlotRow slot, EditGroup group)
    {
        if (slot.Applied is null)
        {
            return;
        }
        var answer = System.Windows.MessageBox.Show(
            System.Windows.Application.Current.MainWindow,
            $"Remove the {group.Label.ToLowerInvariant()} changes from {slot.Title}?\n\nEverything else waiting for this save stays.",
            "Remove changes", System.Windows.MessageBoxButton.OKCancel, System.Windows.MessageBoxImage.Question, System.Windows.MessageBoxResult.Cancel);
        if (answer == System.Windows.MessageBoxResult.OK)
        {
            await _shell.Client.SetEditsAsync(slot.File, _state?.SelectionId, EditGroups.Without(slot.Applied, group));
            await _shell.RefreshAsync();
            _shell.Show($"{group.Label} changes removed from {slot.Title}.", MessageKind.Success);
        }
    }

    public ICommand RemoveGroupCommand => _removeGroup ??= new RelayCommand(async p =>
    {
        try
        {
            if (p is GroupRow g)
            {
                await RemoveGroupAsync(g.Slot, g.Group);
            }
        }
        catch (Exception e)
        {
            _shell.ShowError(e);
        }
    }, () => !Busy);
    private ICommand? _removeGroup;

    private static JsonArray ToArray(IEnumerable<ValueEdit> edits) =>
        new(edits.Select(e => (JsonNode)new JsonObject { ["inv"] = e.Inv, ["idx"] = e.Idx, ["value"] = e.Value, ["newValue"] = e.NewValue }).ToArray());

    private static string Signature(IReadOnlyList<SaveSlot> slots)
    {
        var sb = new StringBuilder();
        foreach (var s in slots)
        {
            sb.Append(s.File).Append('|').Append(s.Modified).Append('|').Append(s.Decrypt).Append('|');
            foreach (var m in s.Money)
            {
                sb.Append(m.Idx).Append('=').Append(m.Value).Append(',');
            }
            foreach (var a in s.Ammo)
            {
                sb.Append(a.Idx).Append('=').Append(a.Value).Append(',');
            }
            sb.Append(';');
        }
        return sb.ToString();
    }
}

public sealed class SlotRow : ObservableObject
{
    public SlotRow(SaveSlot slot)
    {
        File = slot.File;
        Modified = slot.Modified;
        CanEdit = slot.CanEdit;
        Title = slot.Subtitle.Length > 0 ? slot.Subtitle : slot.IsAutosave ? "Autosave" : slot.File;
        Detail = string.Join(", ", new[]
        {
            slot.IsAutosave ? "Autosave" : "Manual save",
            FormatDate(slot.SavedAt),
            slot.Modified ? "edited" : null,
            slot.Decrypt is { } d ? $"decrypt {d}" : null,
        }.Where(x => !string.IsNullOrEmpty(x)));

        Money = slot.Money.Where(m => m.Editable).Select(m => new ValueRow(m.Label, null, m.Inv, m.Idx, m.Value, slot.PendingValue(m.Inv, m.Idx, m.Value, "money"), m.Max, this)).ToList();
        Ammo = slot.Ammo.Where(a => a.Full > 0).Select(a => new ValueRow(a.Label, a.Owner, a.Inv, a.Idx, a.Value, slot.PendingValue(a.Inv, a.Idx, a.Value, "ammo"), a.Full, this)).ToList();
        Changes = slot.Changes.Count > 40 ? [.. slot.Changes.Take(40), $"…and {slot.Changes.Count - 40} more"] : slot.Changes;
        Applied = slot.Applied;
        Groups = EditGroups.Read(slot.Applied).Select(g => new GroupRow(g, this)).ToList();
    }

    internal System.Text.Json.Nodes.JsonObject? Applied { get; }

    /// <summary>The waiting edits by area, each removable on its own.</summary>
    public IReadOnlyList<GroupRow> Groups { get; }
    public bool HasGroups => Groups.Count > 0;

    public string File { get; }
    public string Title { get; }
    public string Detail { get; }
    public bool Modified { get; }
    public bool CanEdit { get; }
    public IReadOnlyList<ValueRow> Money { get; }
    public IReadOnlyList<ValueRow> Ammo { get; }

    /// <summary>Every change waiting to be sent for this save, from all the edit pages.</summary>
    public IReadOnlyList<string> Changes { get; }
    public bool HasChangesPending => Changes.Count > 0;
    public bool HasMoney => Money.Count > 0;
    public bool HasAmmo => Ammo.Count > 0;
    public bool HasChanges => Money.Any(m => m.HasChange) || Ammo.Any(a => a.HasChange);
    public bool IsValid => Money.All(m => m.IsValid) && Ammo.All(a => a.IsValid);

    public void Reset()
    {
        foreach (var row in Money.Concat(Ammo))
        {
            row.Reset();
        }
    }

    internal void RowChanged()
    {
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(IsValid));
        CommandManager.InvalidateRequerySuggested();
    }

    private static string? FormatDate(string? iso) =>
        DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)
            ? when.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
            : null;
}

/// <summary>One editable number: the value in the save, its limit, and what the user typed.</summary>
public sealed class ValueRow : ObservableObject
{
    private readonly SlotRow _owner;
    private string _text;
    private string? _error;

    public ValueRow(string label, string? owner, int inv, int idx, long original, long pending, long max, SlotRow slot)
    {
        Label = owner is null ? label : $"{label} ({owner})";
        Inv = inv;
        Idx = idx;
        Current = original;
        Pending = pending;
        Max = max;
        _owner = slot;
        _text = pending.ToString("N0", CultureInfo.CurrentCulture);
        SetMaxCommand = new RelayCommand(_ => Text = Max.ToString("N0", CultureInfo.CurrentCulture));
    }

    public string Label { get; }
    public int Inv { get; }
    public int Idx { get; }
    /// <summary>The value in the save as downloaded (what the engine checks an edit against).</summary>
    public long Current { get; }
    /// <summary>The value it will have once sent: an earlier edit's, or the original.</summary>
    public long Pending { get; }
    public long Max { get; }
    public string MaxText => Pending != Current
        ? $"Up to {Max.ToString("N0", CultureInfo.CurrentCulture)}. Was {Current.ToString("N0", CultureInfo.CurrentCulture)} before your edits."
        : $"Up to {Max.ToString("N0", CultureInfo.CurrentCulture)}";
    public ICommand SetMaxCommand { get; }

    public string Text
    {
        get => _text;
        set
        {
            if (SetProperty(ref _text, value))
            {
                Validate();
                _owner.RowChanged();
            }
        }
    }

    public string? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    /// <summary>
    /// Accepts "85000", "85,000" (en) and "85 000" (fr-CA uses a narrow
    /// no-break space), so every grouping style the user might type works.
    /// </summary>
    public long? Parsed
    {
        get
        {
            var digits = string.Concat(_text.Where(c => !char.IsWhiteSpace(c)));
            return long.TryParse(digits, NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var v)
                   || long.TryParse(digits, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out v)
                ? v
                : null;
        }
    }

    public bool IsValid => Error is null;

    public bool HasChange => Parsed is { } v && v != Pending && IsValid;

    public ValueEdit ToEdit() => new(Inv, Idx, Current, Parsed ?? Current);

    public void Reset() => Text = Pending.ToString("N0", CultureInfo.CurrentCulture);

    private void Validate()
    {
        Error = Parsed switch
        {
            null => "Enter a whole number.",
            < 0 => "Can't be below 0.",
            { } v when v > Max => $"The most this save allows is {Max.ToString("N0", CultureInfo.CurrentCulture)}.",
            _ => null,
        };
        OnPropertyChanged(nameof(IsValid));
        OnPropertyChanged(nameof(HasChange));
    }
}

public sealed record GroupRow(EditGroup Group, SlotRow Slot)
{
    public string Label => Group.Label;
    public string CountText => Group.Count == 1 ? "1 change" : $"{Group.Count} changes";
}
