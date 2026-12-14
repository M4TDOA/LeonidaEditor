using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using LeonidaEditor.Core.Engine;

namespace LeonidaEditor.ViewModels;

/// <summary>
/// The Mod shop dialog for one car: a choice per part slot and the paint finish. Starts from the edit
/// waiting to be sent, if there is one, else from the car as saved. Only slots that differ from the saved
/// car are sent.
/// </summary>
public sealed class ModShopViewModel : ObservableObject
{
    private readonly OwnedCar _car;
    private FinishChoice? _finish;

    public ModShopViewModel(OwnedCar car, IReadOnlyList<ModSlot> slots, IReadOnlyList<PaintFinish> finishes, JsonNode? pendingMods, JsonNode? pendingFinish)
    {
        _car = car;
        Title = car.Label;
        var pending = pendingMods?["set"] as JsonObject;
        if (car.CanMod)
        {
            foreach (var slot in slots)
            {
                var now = car.Parts.TryGetValue(slot.Slot, out var p) ? p : null;
                var want = pending is not null && pending.ContainsKey(slot.Slot) ? EngineState.ReadString(pending[slot.Slot]) : now;
                Slots.Add(new ModSlotRow(slot, now, want));
            }
        }
        if (car.CanPaint)
        {
            foreach (var f in finishes)
            {
                Finishes.Add(new FinishChoice(f.Item, f.Name));
            }
            if (car.Finish is { } item && Finishes.All(f => f.Item != item))
            {
                Finishes.Insert(0, new FinishChoice(item, car.FinishName ?? "Current finish"));
            }
            var wantFinish = EngineState.ReadString(pendingFinish?["finish"]) ?? car.Finish;
            _finish = Finishes.FirstOrDefault(f => f.Item == wantFinish);
        }
    }

    public string Title { get; }
    public ObservableCollection<ModSlotRow> Slots { get; } = [];
    public ObservableCollection<FinishChoice> Finishes { get; } = [];
    public bool HasPaint => Finishes.Count > 0;
    public bool HasParts => Slots.Count > 0;
    public string Empty => HasParts || HasPaint ? "" : "The engine has no parts or paint finishes for this car.";

    public FinishChoice? Finish
    {
        get => _finish;
        set => SetProperty(ref _finish, value);
    }

    /// <summary>The garage edit for what changed, or null when nothing did.</summary>
    public JsonObject? BuildChange()
    {
        var garage = new JsonObject();
        var set = new JsonObject();
        foreach (var row in Slots.Where(r => r.Changed))
        {
            set[row.Slot] = row.Selected?.Part is { } part ? JsonValue.Create(part) : null;
        }
        if (set.Count > 0)
        {
            garage["mods"] = new JsonArray(new JsonObject { ["key"] = _car.Key, ["set"] = set });
        }
        if (_finish is { } f && f.Item != _car.Finish)
        {
            garage["finishes"] = new JsonArray(new JsonObject { ["key"] = _car.Key, ["finish"] = f.Item });
        }
        if (garage.Count == 0)
        {
            return null;
        }
        garage["experimental"] = true;
        return new JsonObject { ["garage"] = garage };
    }
}

public sealed record PartChoice(string? Part, string Name)
{
    public override string ToString() => Name;
}

public sealed record FinishChoice(string Item, string Name)
{
    public override string ToString() => Name;
}

public sealed class ModSlotRow : ObservableObject
{
    private readonly string? _now;
    private PartChoice? _selected;

    public ModSlotRow(ModSlot slot, string? now, string? want)
    {
        Slot = slot.Slot;
        Label = slot.Label;
        _now = now;
        if (slot.Nullable)
        {
            Options.Add(new PartChoice(null, "None"));
        }
        foreach (var (part, name) in slot.Options)
        {
            Options.Add(new PartChoice(part, name));
        }
        if (now is not null && Options.All(o => o.Part != now))
        {
            Options.Insert(0, new PartChoice(now, "Current part"));
        }
        _selected = Options.FirstOrDefault(o => o.Part == want) ?? Options.FirstOrDefault(o => o.Part == now);
    }

    public string Slot { get; }
    public string Label { get; }
    public ObservableCollection<PartChoice> Options { get; } = [];

    public PartChoice? Selected
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }

    public bool Changed => _selected is not null && _selected.Part != _now;
}
